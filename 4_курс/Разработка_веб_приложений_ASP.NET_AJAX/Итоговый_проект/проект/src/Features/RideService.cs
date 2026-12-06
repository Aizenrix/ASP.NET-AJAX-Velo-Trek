using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VeloTracker.Data;
using VeloTracker.Hubs;
using VeloTracker.Security;

namespace VeloTracker.Features;

public sealed class RideService(AppDb db, Queries queries, UserManager<AppUser> users,
    IAuthorizationService authorization, LiveEvents live)
{
    public async Task<Ride> Create(CreateRideDto input, ClaimsPrincipal user)
    {
        var startAt = ReadStart(input);
        if (startAt <= DateTime.UtcNow) throw DomainException.Invalid("Дата поездки должна быть в будущем.");
        await using var tx = await db.Database.BeginTransactionAsync();
        if (!await queries.PublicRoutes.AnyAsync(x => x.Id == input.RouteId))
            throw DomainException.Invalid("Выберите опубликованный маршрут.");
        var organizer = await users.FindByIdAsync(user.UserId()) ?? throw DomainException.Forbidden();
        if (!await users.IsInRoleAsync(organizer, "Organizer"))
        {
            var result = await users.AddToRoleAsync(organizer, "Organizer");
            if (!result.Succeeded) throw DomainException.Conflict("Роль организатора пока не удалось назначить.");
        }
        var ride = new Ride { OrganizerId = organizer.Id, RouteId = input.RouteId };
        Apply(ride, input, startAt);
        db.Rides.Add(ride);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        await live.Enroll(organizer.Id, ride.Id);
        return (await queries.FindRide(ride.Id))!;
    }

    public async Task<Ride> Update(int id, CreateRideDto input, ClaimsPrincipal user)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var ride = await queries.FindRide(id) ?? throw DomainException.Missing();
        await RequireManager(user, ride);
        if (ride.Status is RideStatus.Completed or RideStatus.Cancelled)
            throw DomainException.Conflict("Завершённую или отменённую поездку нельзя изменить.");
        if (!CanChangeStatus(ride.Status, input.Status))
            throw DomainException.Conflict("Такой переход статуса недоступен.");
        if (input.RouteId != ride.RouteId)
            throw DomainException.Invalid("Маршрут существующей поездки изменить нельзя.");

        var startAt = ReadStart(input);
        if (startAt != ride.StartAt && (ride.Status != RideStatus.Planned || startAt <= DateTime.UtcNow))
            throw DomainException.Invalid("Для переноса запланированной поездки укажите время в будущем.");
        if (ride.Participants.Count(x => x.Status != ParticipationStatus.Cancelled) > input.MaxParticipants)
            throw DomainException.Conflict("Лимит меньше числа записавшихся участников.");

        var statusChanged = ride.Status != input.Status;
        var changed = statusChanged || ride.StartAt != startAt || ride.MeetingPoint != input.MeetingPoint.Trim() ||
            ride.MaxParticipants != input.MaxParticipants || ride.Title != input.Title.Trim() ||
            ride.Description != input.Description.Trim();
        Apply(ride, input, startAt);
        ride.Status = input.Status;
        var notices = changed ? NotifyParticipants(ride, statusChanged ? "RideStatusChanged" : "RideUpdated",
            statusChanged ? $"«{ride.Title}»: {DisplayText.RideStatusName(ride.Status)}." :
            $"Организатор обновил поездку «{ride.Title}».") : [];
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        if (changed) await BroadcastChange(ride, notices, statusChanged);
        return ride;
    }

    public async Task<RideDetailsDto> ChangeParticipation(int rideId, ClaimsPrincipal user, bool join)
    {
        // SQLite begins an immediate write transaction. The slot check and update share its lock.
        await using var tx = await db.Database.BeginTransactionAsync();
        var ride = await queries.FindRide(rideId) ?? throw DomainException.Missing();
        if (!user.CanSee(ride)) throw DomainException.Missing();
        var id = user.UserId();
        var account = await db.Users.SingleOrDefaultAsync(x => x.Id == id && !x.IsBlocked) ?? throw DomainException.Forbidden();
        var participation = ride.Participants.SingleOrDefault(x => x.UserId == id);
        if (join)
        {
            var allowed = await authorization.AuthorizeAsync(user, new JoinConditions(ride, account.IsBlocked), Access.JoinRide);
            if (!allowed.Succeeded)
            {
                if (participation?.Status == ParticipationStatus.Confirmed)
                    throw DomainException.Conflict("Вы уже записаны на эту поездку.");
                if (Queries.Spots(ride) == 0) throw DomainException.Conflict("Свободных мест больше нет.");
                throw DomainException.Conflict("Запись на эту поездку закрыта.");
            }
            if (participation is null)
                ride.Participants.Add(new Participation { RideId = ride.Id, UserId = id, User = account });
            else
            {
                participation.Status = ParticipationStatus.Confirmed;
                participation.JoinedAt = DateTime.UtcNow;
            }
        }
        else
        {
            if (participation?.Status != ParticipationStatus.Confirmed || ride.Status != RideStatus.Planned || ride.StartAt <= DateTime.UtcNow)
                throw DomainException.Conflict("Сейчас отменить участие нельзя.");
            participation.Status = ParticipationStatus.Cancelled;
        }

        var eventName = join ? "ParticipantJoined" : "ParticipantLeft";
        var notices = NotifyParticipants(ride, "SpotsUpdated", $"В поездке «{ride.Title}» свободных мест: {Queries.Spots(ride)}.",
            includeOrganizer: true, except: id);
        notices.Add(AddNotice(id, eventName, join ? $"Вы записались на поездку «{ride.Title}»." :
            $"Вы отменили участие в поездке «{ride.Title}».", rideId));

        await db.SaveChangesAsync();
        await tx.CommitAsync();
        if (join) await live.Enroll(id, rideId);
        await live.Group(RideHub.RideGroup(rideId), eventName, new { rideId, userId = id, fullName = account.FullName });
        await BroadcastChange(ride, notices, false);
        return Queries.RideDetails(ride);
    }

    public async Task SetAttendance(int rideId, string participantId, ParticipationStatus status, ClaimsPrincipal user)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var ride = await queries.FindRide(rideId) ?? throw DomainException.Missing();
        await RequireManager(user, ride);
        if (ride.Status is not (RideStatus.Started or RideStatus.Completed) || status is not (ParticipationStatus.Attended or ParticipationStatus.NoShow))
            throw DomainException.Conflict("Отметить явку можно после начала поездки.");
        var participant = ride.Participants.SingleOrDefault(x => x.UserId == participantId && x.Status != ParticipationStatus.Cancelled)
            ?? throw DomainException.Missing();
        participant.Status = status;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        await BroadcastChange(ride, [], false);
    }

    public List<Notification> NotifyParticipants(Ride ride, string type, string message, bool includeOrganizer = false, string? except = null)
    {
        var recipients = ride.Participants.Where(x => x.Status != ParticipationStatus.Cancelled).Select(x => x.UserId);
        if (includeOrganizer) recipients = recipients.Append(ride.OrganizerId);
        return recipients.Distinct().Where(x => x != except).Select(x => AddNotice(x, type, message, ride.Id)).ToList();
    }

    public Notification AddNotice(string userId, string type, string message, int? rideId)
    {
        var notification = new Notification { UserId = userId, Type = type, Message = message, RideId = rideId };
        db.Notifications.Add(notification);
        return notification;
    }

    public async Task BroadcastChange(Ride ride, List<Notification> notices, bool statusChanged)
    {
        var group = RideHub.RideGroup(ride.Id);
        if (statusChanged)
            await live.Group(group, "RideStatusChanged", new { rideId = ride.Id, status = ride.Status.ToString() });
        await live.Group(group, "SpotsUpdated", new { rideId = ride.Id, spots = Queries.Spots(ride) });
        foreach (var notice in notices) await live.Notice(notice);
    }

    private async Task RequireManager(ClaimsPrincipal user, Ride ride)
    {
        if (!(await authorization.AuthorizeAsync(user, ride, Access.ManageRide)).Succeeded) throw DomainException.Forbidden();
    }

    private static DateTime ReadStart(CreateRideDto input) => input.StartAt is { Year: >= 2000 and <= 2100 } start
        ? DisplayText.FromMoscow(start)
        : throw DomainException.Invalid("Укажите дату поездки с годом от 2000 до 2100.");

    private static bool CanChangeStatus(RideStatus current, RideStatus next) => current == next ||
        (current, next) is (RideStatus.Planned, RideStatus.Started or RideStatus.Cancelled) or
            (RideStatus.Started, RideStatus.Completed or RideStatus.Cancelled);

    private static void Apply(Ride ride, CreateRideDto input, DateTime startAt)
    {
        ride.Title = input.Title.Trim();
        ride.Description = input.Description.Trim();
        ride.StartAt = startAt;
        ride.MeetingPoint = input.MeetingPoint.Trim();
        ride.MaxParticipants = input.MaxParticipants;
    }
}
