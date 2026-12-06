using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using VeloTracker.Data;
using VeloTracker.Hubs;
using VeloTracker.Security;

namespace VeloTracker.Features;

public sealed class SocialService(AppDb db, Queries queries, IAuthorizationService authorization,
    RideService rides, LiveEvents live)
{
    public async Task<object> ToggleLike(int id, ClaimsPrincipal user)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var route = await queries.FindRoute(id) ?? throw DomainException.Missing();
        if (!user.CanSee(route)) throw DomainException.Missing();
        var userId = user.UserId();
        var existing = await db.Likes.FindAsync(id, userId);
        if (existing is null) db.Likes.Add(new RouteLike { RouteId = id, UserId = userId });
        else db.Likes.Remove(existing);
        await db.SaveChangesAsync();
        var count = await db.Likes.CountAsync(x => x.RouteId == id);
        await tx.CommitAsync();
        return new { liked = existing is null, likesCount = count };
    }

    public async Task<CommentDto> AddComment(int id, int? rideId, CommentInput input, ClaimsPrincipal user)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var (route, ride) = await CheckDiscussion(id, rideId, user);
        if (ride is not null && input.Rating is not null)
            throw DomainException.Invalid("Оценку можно поставить на странице маршрута.");
        var account = await db.Users.SingleAsync(x => x.Id == user.UserId());
        var comment = new Comment { RouteId = id, RideId = rideId, Author = account, AuthorId = account.Id,
            Text = input.Text.Trim(), Rating = input.Rating };
        if (comment.Rating is not null && await queries.VisibleComments.AnyAsync(x =>
                x.RouteId == id && x.AuthorId == account.Id && x.Rating != null))
            throw DomainException.Conflict("Вы уже оценили этот маршрут. Можно оставить комментарий без оценки.");

        db.Comments.Add(comment);
        var recipient = ride?.OrganizerId ?? route.AuthorId;
        var notice = recipient != account.Id ? rides.AddNotice(recipient, "NewComment",
            $"Новый комментарий к «{ride?.Title ?? route.Title}».", rideId) : null;

        await db.SaveChangesAsync();
        await tx.CommitAsync();
        var commentDto = Queries.Comment(comment);
        var group = rideId is { } trip ? RideHub.RideGroup(trip) : RideHub.RouteGroup(id);
        // Clients load the comment over HTTP, where visibility is checked again.
        await live.Group(group, "NewComment", new { routeId = id, rideId, commentId = comment.Id });
        if (notice is not null) await live.Notice(notice);
        return commentDto;
    }

    public async Task<(CycleRoute Route, Ride? Ride)> CheckDiscussion(int id, int? rideId, ClaimsPrincipal user)
    {
        var ride = rideId is { } trip ? await queries.FindRide(trip) : null;
        if (rideId is not null && (ride is null || ride.RouteId != id)) throw DomainException.Missing();
        var route = ride?.Route ?? await queries.FindRoute(id) ?? throw DomainException.Missing();
        if (!queries.CanViewDiscussion(user, route, ride)) throw DomainException.Missing();
        return (route, ride);
    }

    public async Task DeleteComment(int id, ClaimsPrincipal user)
    {
        var comment = await queries.VisibleComments.SingleOrDefaultAsync(x => x.Id == id) ?? throw DomainException.Missing();
        if (!(await authorization.AuthorizeAsync(user, comment, Access.ModerateComment)).Succeeded)
            throw DomainException.Forbidden();
        comment.IsDeleted = true;
        comment.UpdatedAt = DateTime.UtcNow;
        if (user.IsAdmin()) comment.ModerationStatus = ModerationStatus.Removed;
        await db.SaveChangesAsync();
        var group = comment.RideId is { } trip ? RideHub.RideGroup(trip) : RideHub.RouteGroup(comment.RouteId);
        await live.Group(group, "CommentRemoved", new { commentId = id });
    }

    public async Task<NotificationDto> ReadNotice(int id, ClaimsPrincipal user)
    {
        var notice = await db.Notifications.FindAsync(id) ?? throw DomainException.Missing();
        if (!(await authorization.AuthorizeAsync(user, notice, Access.PrivateNotifications)).Succeeded) throw DomainException.Missing();
        notice.IsRead = true;
        await db.SaveChangesAsync();
        return Queries.Notice(notice);
    }
}
