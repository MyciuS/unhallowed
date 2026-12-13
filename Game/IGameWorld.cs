using Isaac.Game.Entities;
using Isaac.Net;

namespace Isaac.Game;

/// <summary>
/// PROXY pattern, the Subject: everything the <see cref="HostSession"/> needs from the game.
/// Both the real <see cref="World"/> and the <see cref="WorldProxy"/> have these methods.
/// </summary>
public interface IGameWorld
{
    int PlayerCount { get; }
    bool GameOver { get; }

    bool HasPlayer(int id);
    /// <returns>Null if there is no such player, or no player has a body yet.</returns>
    Player? GetPlayer(int id);
    void AddPlayer(int id);
    void RemovePlayer(int id);

    void ShowMessage(string text);
    void Restart();
    void Update(float dt);
    Snapshot BuildSnapshot();
}
