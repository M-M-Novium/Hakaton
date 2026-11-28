namespace TapNi.Api.Infrastructure.Realtime;

/// <summary>
/// Povezani terminali po šalteru, u memoriji (jedna instanca API-ja; design.md, odluka 5).
/// Šalter je „povezan“ dok ima bar jednu otvorenu vezu terminala.
/// </summary>
public sealed class TerminalConnectionTracker
{
    private readonly Dictionary<Guid, HashSet<string>> _connections = [];
    private readonly Lock _lock = new();

    /// <returns><c>true</c> ako je šalter ovim prešao iz „nije povezan“ u „povezan“.</returns>
    public bool Add(Guid deskId, string connectionId)
    {
        lock (_lock)
        {
            if (!_connections.TryGetValue(deskId, out var connections))
            {
                connections = [];
                _connections[deskId] = connections;
            }

            return connections.Add(connectionId) && connections.Count == 1;
        }
    }

    /// <returns><c>true</c> ako je ovim zatvorena poslednja veza terminala tog šaltera.</returns>
    public bool Remove(Guid deskId, string connectionId)
    {
        lock (_lock)
        {
            if (!_connections.TryGetValue(deskId, out var connections) || !connections.Remove(connectionId))
            {
                return false;
            }

            if (connections.Count > 0)
            {
                return false;
            }

            _connections.Remove(deskId);
            return true;
        }
    }

    public bool IsConnected(Guid deskId)
    {
        lock (_lock)
        {
            return _connections.ContainsKey(deskId);
        }
    }
}
