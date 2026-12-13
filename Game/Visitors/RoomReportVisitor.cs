using Isaac.Game.Entities;
using Isaac.Game.Items;

namespace Isaac.Game.Visitors;

/// <summary>VISITOR pattern, a Concrete Visitor: collects a readable summary of the room while it goes from entity to entity.</summary>
public sealed class RoomReportVisitor : IEntityVisitor
{
    private readonly List<string> _players = [];
    private readonly List<string> _enemies = [];
    private readonly List<string> _pickups = [];
    private float _enemyHp;
    private int _playerTears;
    private int _enemyTears;

    public IReadOnlyList<string> Lines =>
    [
        $"Players: {Join(_players)}",
        $"Enemies: {Join(_enemies)}" + (_enemies.Count > 0 ? $" ({_enemyHp:0.#} health left in total)" : ""),
        $"Tears: {_playerTears} from players, {_enemyTears} from enemies",
        $"Pickups: {Join(_pickups)}",
    ];

    public void Visit(Player player) =>
        _players.Add($"P{player.Id + 1} {player.Character.Name} {player.Health}/{player.Stats.MaxHealth}");

    public void Visit(Enemy enemy)
    {
        _enemies.Add(enemy.Kind.ToString());
        _enemyHp += enemy.Hp;
    }

    public void Visit(Tear tear)
    {
        if (tear.FromEnemy) _enemyTears++;
        else _playerTears++;
    }

    public void Visit(Pickup pickup) =>
        _pickups.Add(pickup.Kind == PickupKind.Item ? ItemCatalog.Name(pickup.Item) : pickup.Kind.ToString());

    private static string Join(List<string> parts) => parts.Count == 0 ? "none" : string.Join(", ", parts);
}
