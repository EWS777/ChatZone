using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;

namespace ChatZone.Shared.Hubs;

// Tracks the hub connections of every user so that a user who loses access to a chat
public class ChatGroupManager(IHubContext<ChatZoneHub> hubContext)
{
    private readonly ConcurrentDictionary<int, ConcurrentDictionary<string, HubCallerContext>> _connections = new();

    public void AddConnection(int idPerson, HubCallerContext context) =>
        _connections.GetOrAdd(idPerson, _ => new ConcurrentDictionary<string, HubCallerContext>())[context.ConnectionId] = context;
    
    public void AbortConnections(int idPerson)
    {
        if (!_connections.TryGetValue(idPerson, out var connections)) return;
        foreach (var context in connections.Values) context.Abort();
    }
    
    public void RemoveConnection(int idPerson, string connectionId)
    {
        if (_connections.TryGetValue(idPerson, out var connections)) connections.TryRemove(connectionId, out _);
    }

    public async Task RemoveFromGroupAsync(int idPerson, string groupName, CancellationToken cancellationToken = default)
    {
        if (!_connections.TryGetValue(idPerson, out var connections)) return;
        foreach (var connectionId in connections.Keys)
            await hubContext.Groups.RemoveFromGroupAsync(connectionId, groupName, cancellationToken);
    }

    public async Task RemoveFromGroupAsync(IEnumerable<int> idPersons, string groupName, CancellationToken cancellationToken = default)
    {
        foreach (var idPerson in idPersons)
            await RemoveFromGroupAsync(idPerson, groupName, cancellationToken);
    }
}
