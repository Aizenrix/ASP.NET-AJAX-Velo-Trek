using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using VeloTracker.Data;
using VeloTracker.Security;

namespace VeloTracker.Features;

public sealed class Queries(AppDb db)
{
    public const int PageSize = 12;
    public const int CommentPageSize = 5;

    public IQueryable<CycleRoute> PublicRoutes => db.Routes.Where(x => x.IsPublished && !x.IsModerated && !x.IsDeleted);
    public IQueryable<Ride> PublicRides => db.Rides.Where(x => x.Route.IsPublished && !x.Route.IsModerated && !x.Route.IsDeleted);
    public IQueryable<Comment> VisibleComments => db.Comments.Where(x => !x.IsDeleted && x.ModerationStatus == ModerationStatus.Visible);

    public IQueryable<CycleRoute> ApiRoutes(ClaimsPrincipal user) => db.Routes.Where(x =>
        !x.IsDeleted && (user.IsAdmin() || x.AuthorId == user.UserId()));

    public IQueryable<Ride> ApiRides(ClaimsPrincipal user) => db.Rides.Where(x => user.IsAdmin() ||
        x.OrganizerId == user.UserId() || x.Participants.Any(p =>
            p.UserId == user.UserId() && p.Status != ParticipationStatus.Cancelled));

    public IQueryable<CycleRoute> FilterRoutes(RouteFilter filter, IQueryable<CycleRoute>? source = null)
    {
        var routes = source ?? PublicRoutes;
        if (filter.Difficulty is { } difficulty) routes = routes.Where(x => x.Difficulty == difficulty);
        if (filter.MinKm is { } min) routes = routes.Where(x => x.DistanceKm >= min);
        if (filter.MaxKm is { } max) routes = routes.Where(x => x.DistanceKm <= max);
        return routes.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
            .Skip((filter.Page - 1) * PageSize).Take(PageSize + 1);
    }

    public Task<CycleRoute?> FindRoute(int id) => db.Routes.Include(x => x.Author).FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

    public Task<Ride?> FindRide(int id) => RideGraph(db.Rides).FirstOrDefaultAsync(x => x.Id == id);

    public static IQueryable<Ride> RideGraph(IQueryable<Ride> rides) => rides
        .Include(x => x.Route).Include(x => x.Organizer).Include(x => x.Participants).ThenInclude(x => x.User);

    public async Task<RouteV2DetailsDto> V2(CycleRoute route)
    {
        var comments = VisibleComments.Where(x => x.RouteId == route.Id && x.RideId == null);
        var ratings = await comments.Where(x => x.Rating != null).Select(x => x.Rating!.Value).ToListAsync();
        var likes = await db.Likes.CountAsync(x => x.RouteId == route.Id);
        var upcoming = await db.Rides.CountAsync(x => x.RouteId == route.Id && x.Status == RideStatus.Planned && x.StartAt > DateTime.UtcNow);
        var completed = await db.Rides.CountAsync(x => x.RouteId == route.Id && x.Status == RideStatus.Completed);
        return new(route.Id, route.Title, route.DistanceKm, route.Difficulty, route.Description, route.StartPoint, route.EndPoint,
            route.SurfaceType, route.TrackUrl, DisplayText.AsUtc(route.CreatedAt), route.UpdatedAt is { } updated ? DisplayText.AsUtc(updated) : null,
            route.IsPublished, ratings.Count == 0 ? null : Math.Round(ratings.Average(x => (decimal)x), 2), likes, await comments.CountAsync(),
            new(route.AuthorId, route.Author.FullName), new(upcoming, completed, ratings.Count));
    }

    public async Task<List<CommentDto>> Comments(int routeId, int? rideId, int? beforeId, int take = CommentPageSize)
    {
        var comments = await VisibleComments.Include(x => x.Author)
            .Where(x => x.RouteId == routeId && x.RideId == rideId && (beforeId == null || x.Id < beforeId))
            .OrderByDescending(x => x.Id).Take(take).ToListAsync();
        return comments.Select(Comment).ToList();
    }

    public bool CanViewDiscussion(ClaimsPrincipal user, CycleRoute route, Ride? ride) =>
        ride is null ? user.CanSee(route) : user.CanSee(ride);

    public async Task<List<NotificationDto>> Notifications(string userId) =>
        (await db.Notifications.Where(x => x.UserId == userId).OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id).ToListAsync()).Select(Notice).ToList();

    public static RouteListItemDto ListItem(CycleRoute route) => new(route.Id, route.Title, route.DistanceKm, route.Difficulty);
    public static RouteDetailsDto RouteDetails(CycleRoute route) => new(route.Id, route.Title, route.DistanceKm,
        route.Difficulty, route.Description, route.StartPoint, route.EndPoint, route.SurfaceType, route.TrackUrl,
        DisplayText.AsUtc(route.CreatedAt), route.UpdatedAt is { } updated ? DisplayText.AsUtc(updated) : null, route.IsPublished);
    public static RideDetailsDto RideDetails(Ride ride) => new(ride.Id, ride.RouteId, ride.Route.Title, ride.Title,
        ride.Description, DisplayText.AsUtc(ride.StartAt), ride.MeetingPoint, ride.MaxParticipants, ride.Status,
        new(ride.OrganizerId, ride.Organizer.FullName), Spots(ride), ride.Participants
            .Where(x => x.Status != ParticipationStatus.Cancelled).OrderBy(x => x.JoinedAt)
            .Select(x => new ParticipantDto(x.UserId, x.User.FullName, x.Status)).ToList());
    public static int Spots(Ride ride) => Math.Max(0, ride.MaxParticipants - ride.Participants.Count(x => x.Status != ParticipationStatus.Cancelled));
    public static CommentDto Comment(Comment comment) => new(comment.Id, new(comment.AuthorId, comment.Author.FullName),
        comment.Text, DisplayText.AsUtc(comment.CreatedAt), comment.Rating);
    public static NotificationDto Notice(Notification n) => new(n.Id, n.Type, n.Message, n.RideId, DisplayText.AsUtc(n.CreatedAt), n.IsRead);
}
