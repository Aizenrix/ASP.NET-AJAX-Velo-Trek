using System.Collections.Concurrent;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using VeloTracker.Data;
using VeloTracker.Features;
using VeloTracker.Security;

namespace VeloTracker.Hubs;

[Authorize]
public sealed class RideHub(AppDb db, Queries queries, HubConnections connections, ILogger<RideHub> logger) : Hub
{
    public static string RideGroup(int id) => $"ride-{id}";
    public static string RouteGroup(int id) => $"route-{id}";

    public override async Task OnConnectedAsync()
    {
        var user = Context.User!;
        var id = user.UserId();
        connections.Add(Context.ConnectionId, id, Context.Abort);
        if (!await db.Users.AnyAsync(x => x.Id == id && !x.IsBlocked))
        {
            Context.Abort();
            return;
        }

        var rides = await db.Rides.Where(x => x.OrganizerId == id ||
                x.Participants.Any(p => p.UserId == id && p.Status == ParticipationStatus.Confirmed))
            .Select(x => x.Id).ToListAsync();
        foreach (var ride in rides)
            await Groups.AddToGroupAsync(Context.ConnectionId, RideGroup(ride));

        logger.LogDebug("SignalR connected: {ConnectionId}", Context.ConnectionId);
        await base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        connections.Remove(Context.ConnectionId);
        logger.LogDebug(exception, "SignalR disconnected: {ConnectionId}", Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }

    public async Task JoinRideGroup(int rideId)
    {
        var ride = await queries.FindRide(rideId);
        if (ride is null || !Context.User!.CanSee(ride))
            throw new HubException("Поездка недоступна.");
        await Groups.AddToGroupAsync(Context.ConnectionId, RideGroup(rideId));
    }

    public Task LeaveRideGroup(int rideId) => Groups.RemoveFromGroupAsync(Context.ConnectionId, RideGroup(rideId));

    public async Task JoinRouteGroup(int routeId)
    {
        var route = await queries.FindRoute(routeId);
        if (route is null || !Context.User!.CanSee(route))
            throw new HubException("Маршрут недоступен.");
        await Groups.AddToGroupAsync(Context.ConnectionId, RouteGroup(routeId));
    }

    public Task LeaveRouteGroup(int routeId) => Groups.RemoveFromGroupAsync(Context.ConnectionId, RouteGroup(routeId));
}

public sealed class HubConnections
{
    private readonly ConcurrentDictionary<string, (string UserId, Action Abort)> connections = new();

    public void Add(string connectionId, string userId, Action abort) => connections[connectionId] = (userId, abort);
    public void Remove(string connectionId) => connections.TryRemove(connectionId, out _);

    public IEnumerable<string> ForUser(string userId) =>
        connections.Where(x => x.Value.UserId == userId).Select(x => x.Key);

    public void Disconnect(string userId)
    {
        foreach (var item in connections.Values.Where(x => x.UserId == userId))
            item.Abort();
    }
}

public sealed class LiveEvents(IHubContext<RideHub> hub, HubConnections connections, ILogger<LiveEvents> logger)
{
    public Task Group(string group, string name, object value) =>
        Send(() => hub.Clients.Group(group).SendAsync(name, value));
    public Task Notice(Notification notification) =>
        Send(() => hub.Clients.User(notification.UserId).SendAsync("NotificationReceived", Queries.Notice(notification)));

    public async Task Enroll(string userId, int rideId)
    {
        foreach (var connectionId in connections.ForUser(userId))
            await Send(() => hub.Groups.AddToGroupAsync(connectionId, RideHub.RideGroup(rideId)));
    }

    private async Task Send(Func<Task> send)
    {
        try { await send(); }
        catch (Exception ex) { logger.LogWarning(ex, "SignalR event could not be sent"); }
    }
}
