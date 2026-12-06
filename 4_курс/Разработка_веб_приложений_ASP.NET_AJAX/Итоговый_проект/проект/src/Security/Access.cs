using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using VeloTracker.Data;

namespace VeloTracker.Security;

public static class Access
{
    public const string EditRoute = "CanEditRoute";
    public const string DeleteRoute = "CanDeleteRoute";
    public const string ManageRide = "CanManageRide";
    public const string ModerateComment = "CanModerateComment";
    public const string JoinRide = "CanJoinRide";
    public const string PrivateNotifications = "CanViewPrivateNotifications";

    public static string UserId(this ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
    public static bool IsAdmin(this ClaimsPrincipal user) => user.IsInRole("Admin");
    public static bool CanSee(this ClaimsPrincipal user, CycleRoute route) => !route.IsDeleted &&
        ((route.IsPublished && !route.IsModerated) || user.UserId() == route.AuthorId || user.IsAdmin());

    public static bool CanSee(this ClaimsPrincipal user, Ride ride) =>
        user.UserId() == ride.OrganizerId || user.IsAdmin() ||
        ride.Participants.Any(x => x.UserId == user.UserId() && x.Status != ParticipationStatus.Cancelled) ||
        user.CanSee(ride.Route);

    public static void Register(AuthorizationOptions options)
    {
        foreach (var name in new[] { EditRoute, DeleteRoute, ManageRide, ModerateComment, JoinRide, PrivateNotifications })
            options.AddPolicy(name, p => p.RequireAuthenticatedUser().AddRequirements(new ResourceRule(name)));
    }
}

public sealed record JoinConditions(Ride Ride, bool IsBlocked);
public sealed record ResourceRule(string Policy) : IAuthorizationRequirement;

public sealed class ResourceHandler : AuthorizationHandler<ResourceRule>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, ResourceRule rule)
    {
        var user = context.User;
        var id = user.UserId();
        if (id.Length == 0) return Task.CompletedTask;

        var allowed = (rule.Policy, context.Resource) switch
        {
            (Access.EditRoute or Access.DeleteRoute, CycleRoute route) => user.IsAdmin() || id == route.AuthorId,
            (Access.ManageRide, Ride ride) => user.IsAdmin() || id == ride.OrganizerId,
            (Access.ModerateComment, Comment comment) => user.IsAdmin() || id == comment.AuthorId,
            (Access.PrivateNotifications, Notification notice) => id == notice.UserId,
            (Access.JoinRide, JoinConditions state) => CanJoin(state, id),
            _ => false
        };
        if (allowed) context.Succeed(rule);
        return Task.CompletedTask;
    }

    private static bool CanJoin(JoinConditions state, string id)
    {
        var ride = state.Ride;
        return !state.IsBlocked && ride.Status == RideStatus.Planned && ride.StartAt > DateTime.UtcNow &&
            ride.Route.IsPublished && !ride.Route.IsModerated && !ride.Route.IsDeleted &&
            ride.Participants.Count(x => x.Status == ParticipationStatus.Confirmed) < ride.MaxParticipants &&
            !ride.Participants.Any(x => x.UserId == id && x.Status == ParticipationStatus.Confirmed);
    }
}
