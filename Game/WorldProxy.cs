using Isaac.Core;
using Isaac.Game.Entities;
using Isaac.Net;

namespace Isaac.Game;

/// <summary>
/// PROXY pattern, the Proxy (a virtual proxy): stands in for the <see cref="World"/> while players
/// are still joining. Creating a World builds a whole floor, so it is only created once
/// <c>playersToStart</c> players are in; until then the proxy just remembers who joined and
/// sends a "waiting" snapshot. After that every call is passed on to the real World.
/// </summary>
public sealed class WorldProxy(int playersToStart) : IGameWorld
{
    private readonly SortedSet<int> _waiting = new(); // ids that joined before the match started
    private World? _world;

    /// <summary>The real World, or null while the match has not started yet.</summary>
    public World? RealWorld => _world;

    public bool Started => _world != null;

    public int PlayerCount => _world?.Players.Count ?? _waiting.Count;

    public bool GameOver => _world?.GameOver ?? false;

    public bool HasPlayer(int id) => _world?.Players.ContainsKey(id) ?? _waiting.Contains(id);

    // Players only get a body when the World is created.
    public Player? GetPlayer(int id) => _world?.Players.GetValueOrDefault(id);

    public void AddPlayer(int id)
    {
        if (_world != null)
        {
            _world.AddPlayer(id);
            return;
        }
        _waiting.Add(id);
        if (_waiting.Count >= playersToStart)
            StartMatch();
    }

    public void RemovePlayer(int id)
    {
        if (_world == null)
        {
            _waiting.Remove(id);
            return;
        }
        _world.RemovePlayer(id);
        // Everybody left: drop the World, so the next group waits in the lobby and gets a fresh run.
        if (_world.Players.Count == 0)
        {
            _world = null;
            GameLogger.Instance.Log("Everybody left, back to waiting for players");
        }
    }

    private void StartMatch()
    {
        _world = new World();
        foreach (int id in _waiting)
            _world.AddPlayer(id);
        _waiting.Clear();
        GameLogger.Instance.Log($"Match started with {_world.Players.Count} players");
    }

    // There is nobody in the game to show a message to before it starts.
    public void ShowMessage(string text) => _world?.ShowMessage(text);

    public void Restart() => _world?.Restart();

    public void Update(float dt) => _world?.Update(dt);

    public Snapshot BuildSnapshot() =>
        _world?.BuildSnapshot()
        ?? new Snapshot
        {
            Waiting = true,
            PlayersJoined = (byte)_waiting.Count,
            PlayersNeeded = (byte)playersToStart,
        };
}
