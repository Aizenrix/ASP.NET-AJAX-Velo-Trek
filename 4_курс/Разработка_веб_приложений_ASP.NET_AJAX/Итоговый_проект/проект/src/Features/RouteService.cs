using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using VeloTracker.Data;
using VeloTracker.Hubs;
using VeloTracker.Security;

namespace VeloTracker.Features;

public sealed class DomainException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
    public static DomainException Missing() => new(404, "Ресурс не найден.");
    public static DomainException Forbidden() => new(403, "У вас нет прав на это действие.");
    public static DomainException Conflict(string message) => new(409, message);
    public static DomainException Invalid(string message) => new(400, message);
}

public sealed class RouteService(AppDb db, Queries queries, RideService rides, IAuthorizationService authorization, LiveEvents live)
{
    public async Task<CycleRoute> Create(CreateRouteDto input, ClaimsPrincipal user)
    {
        var route = new CycleRoute { AuthorId = user.UserId() };
        Apply(route, input);
        route.Author = await db.Users.SingleAsync(x => x.Id == route.AuthorId);
        db.Routes.Add(route);
        await db.SaveChangesAsync();
        return route;
    }

    public async Task<CycleRoute> Update(int id, CreateRouteDto input, ClaimsPrincipal user)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var route = await queries.FindRoute(id) ?? throw DomainException.Missing();
        await Require(user, route, Access.EditRoute);
        if (!input.IsPublished && route.IsPublished && await ActiveRides(id).AnyAsync())
            throw DomainException.Conflict("Сначала отмените или завершите активные поездки по этому маршруту.");
        Apply(route, input);
        route.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return route;
    }

    public async Task Delete(int id, ClaimsPrincipal user)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var route = await queries.FindRoute(id) ?? throw DomainException.Missing();
        await Require(user, route, Access.DeleteRoute);
        var active = await Queries.RideGraph(ActiveRides(id)).ToListAsync();
        var notices = new List<Notification>();
        foreach (var ride in active)
        {
            var changes = rides.NotifyParticipants(ride, "RideCancelled",
                $"Поездка «{ride.Title}» отменена: маршрут удалён.", includeOrganizer: true);
            foreach (var notice in changes) notice.RideId = null;
            notices.AddRange(changes);
        }
        // Persist the messages without a ride reference before deleting the trip graph.
        await db.SaveChangesAsync();
        db.Routes.Remove(route);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        foreach (var ride in active)
            await live.Group(RideHub.RideGroup(ride.Id), "RideRemoved", new { rideId = ride.Id });
        foreach (var notice in notices) await live.Notice(notice);
    }

    public async Task Moderate(int id, bool hide, ClaimsPrincipal user)
    {
        if (!user.IsAdmin()) throw DomainException.Forbidden();
        await using var tx = await db.Database.BeginTransactionAsync();
        var route = await queries.FindRoute(id) ?? throw DomainException.Missing();
        route.IsModerated = hide;
        route.UpdatedAt = DateTime.UtcNow;
        var cancellations = hide ? await CancelRides(id) : [];
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        await Broadcast(cancellations);
    }

    private IQueryable<Ride> ActiveRides(int id) => db.Rides.Where(x => x.RouteId == id &&
        (x.Status == RideStatus.Planned || x.Status == RideStatus.Started));

    private async Task<List<(Ride Ride, List<Notification> Notices)>> CancelRides(int id)
    {
        var active = await Queries.RideGraph(ActiveRides(id)).ToListAsync();
        var cancellations = new List<(Ride, List<Notification>)>();
        foreach (var ride in active)
        {
            ride.Status = RideStatus.Cancelled;
            cancellations.Add((ride, rides.NotifyParticipants(ride, "RideCancelled",
                $"Поездка «{ride.Title}» отменена: маршрут скрыт.", includeOrganizer: true)));
        }
        return cancellations;
    }

    private async Task Broadcast(List<(Ride Ride, List<Notification> Notices)> changes)
    {
        foreach (var (ride, notices) in changes)
            await rides.BroadcastChange(ride, notices, true);
    }

    private async Task Require(ClaimsPrincipal user, CycleRoute route, string policy)
    {
        if (!(await authorization.AuthorizeAsync(user, route, policy)).Succeeded) throw DomainException.Forbidden();
    }

    private static void Apply(CycleRoute route, CreateRouteDto input)
    {
        route.Title = input.Title.Trim();
        route.Description = input.Description.Trim();
        route.StartPoint = input.StartPoint.Trim();
        route.EndPoint = input.EndPoint.Trim();
        route.DistanceKm = input.DistanceKm;
        route.Difficulty = input.Difficulty;
        route.SurfaceType = input.SurfaceType;
        route.TrackUrl = input.TrackUrl?.Trim();
        route.IsPublished = input.IsPublished;
    }
}
