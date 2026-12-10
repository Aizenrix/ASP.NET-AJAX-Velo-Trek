using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.SignalR;

public sealed class MonitorHub(Presence presence) : Hub
{
    private string Id => Context.ConnectionId;

    public override async Task OnConnectedAsync()
    {
        await presence.Register(Id);
        await Clients.Others.SendAsync("Connected", Id);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await presence.Remove(Id);
        await Clients.All.SendAsync("Disconnected", Id);
    }

    public Task Broadcast(string text) =>
        Clients.All.SendAsync("Broadcast", Id, Require(text, 500));

    public async Task JoinRoom(string room)
    {
        room = Require(room, 50);
        var previous = presence.GetRoom(Id);
        if (previous != room)
        {
            if (previous is not null)
                await Groups.RemoveFromGroupAsync(Id, previous);
            await Groups.AddToGroupAsync(Id, room);
            await presence.SetRoom(Id, room);
        }
        await Clients.Caller.SendAsync("Joined", room);
    }

    public async Task LeaveRoom(string room)
    {
        room = RequireRoom(room);
        await Groups.RemoveFromGroupAsync(Id, room);
        await presence.SetRoom(Id, null);
        await Clients.Caller.SendAsync("Left", room);
    }

    public Task SendRoom(string room, string text) =>
        presence.RoomMessage(RequireRoom(room), Id, Require(text, 500));

    public async Task SendPrivate(string target, string text)
    {
        target = Require(target, 100);
        if (!await presence.PrivateMessage(target, Id, Require(text, 500)))
            throw new HubException("Получатель уже отключился.");
        await Clients.Caller.SendAsync("PrivateSent", target);
    }

    public Task Typing(string room) =>
        Clients.OthersInGroup(RequireRoom(room)).SendAsync("Typing", Id);

    public async IAsyncEnumerable<int> StreamNumbers(int maximum,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (maximum < 1)
            throw new HubException("Введите положительное целое число.");
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(500));
        while (await timer.WaitForNextTickAsync(cancellationToken))
            yield return (int)Random.Shared.NextInt64(1, (long)maximum + 1);
    }

    private string RequireRoom(string room) =>
        presence.GetRoom(Id) == Require(room, 50)
            ? room.Trim()
            : throw new HubException("Сначала войдите в эту комнату.");

    internal static bool Valid(string? value, int limit) =>
        !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= limit;

    private static string Require(string? value, int limit) =>
        Valid(value, limit) ? value!.Trim() : throw new HubException("Проверьте длину поля.");
}
