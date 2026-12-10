using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;

public sealed class Presence(IHubContext<MonitorHub> hub)
{
    private readonly ConcurrentDictionary<string, Participant> users = new();
    private readonly SemaphoreSlim publishLock = new(1);

    public Task Register(string id) => Update(() => users[id] = new(id, null));
    public Task Remove(string id) => Update(() => users.TryRemove(id, out _));

    public Task SetRoom(string id, string? room) => Update(() =>
    {
        if (users.TryGetValue(id, out var participant))
            users.TryUpdate(id, participant with { Room = room }, participant);
    });

    public string? GetRoom(string id) => users.GetValueOrDefault(id)?.Room;

    private async Task Update(Action change)
    {
        await publishLock.WaitAsync();
        try
        {
            change();
            var snapshot = users.Values.OrderBy(user => user.Id).ToArray();
            await hub.Clients.All.SendAsync("PresenceChanged", snapshot.Length, snapshot);
        }
        finally
        {
            publishLock.Release();
        }
    }

    public Task SystemMessage(string text) => hub.Clients.All.SendAsync("SystemMessage", text);

    public Task RoomMessage(string room, string sender, string text) =>
        hub.Clients.Group(room).SendAsync("RoomMessage", room, sender, text);

    public async Task<bool> PrivateMessage(string target, string sender, string text)
    {
        if (!users.ContainsKey(target))
            return false;
        await hub.Clients.Client(target).SendAsync("PrivateMessage", sender, text);
        return true;
    }

    private sealed record Participant(string Id, string? Room);
}
