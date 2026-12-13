using System.Numerics;
using Isaac.Game.Characters;
using Isaac.Game.Items;
using Isaac.Game.Visitors;

namespace Isaac.Game.Entities;

public sealed class Player : IEntity
{
    public const float Radius = 18f;
    public const float InvulnTime = 1.0f;

    /// <param name="character">This player's own clone of a character prototype.</param>
    public Player(int id, Character character)
    {
        Id = id;
        Character = character;
        Health = Stats.MaxHealth;
        HitBlocks = Stats.HitBlocks;
    }

    public int Id { get; }
    public Character Character { get; private set; }
    public Vector2 Pos;
    public Vector2 Vel;
    public IStats Stats => Character.Stats;
    public List<ItemKind> Items => Character.Items;
    public int Health;               // half hearts
    public int HitBlocks;            // blocks left in this room, refilled in the next one
    public float FireCooldown;
    public float Invuln;
    public Vector2 MoveIntent;       // from PlayerInput
    public Vector2 ShootIntent;      // from PlayerInput
    public Vector2 LookDir = new(0, 1);

    public bool Alive => Health > 0;

    public void Accept(IEntityVisitor visitor) => visitor.Visit(this);

    public void GiveItem(ItemKind item)
    {
        int oldMax = Stats.MaxHealth;
        int oldBlocks = Stats.HitBlocks;
        Character.AddItem(item);
        // Gaining a container also fills it; losing one clamps current health.
        if (Stats.MaxHealth > oldMax) Health += Stats.MaxHealth - oldMax;
        Health = Math.Min(Health, Stats.MaxHealth);
        // A new block is ready at once, but does not refill the ones already used in this room.
        HitBlocks += Stats.HitBlocks - oldBlocks;
    }

    /// <summary>Puts back a loadout, health and hit blocks saved earlier, e.g. to undo an item pickup.</summary>
    public void RestoreLoadout(Character character, int health, int hitBlocks)
    {
        Character = character;
        Health = health;
        HitBlocks = hitBlocks;
    }

    // ----------------------------------------------------------- memento

    /// <summary>MEMENTO pattern, the Originator: saves this player's items, stats, health, hit blocks and position.</summary>
    public IPlayerMemento Save()
    {
        // A deep copy (PROTOTYPE pattern), so items picked up after saving don't end up in the save.
        return new Snapshot(Character.DeepClone(), Health, HitBlocks, Pos);
    }

    /// <summary>Puts the player back the way they were when <paramref name="memento"/> was saved.</summary>
    public void Restore(IPlayerMemento memento)
    {
        var snapshot = (Snapshot)memento;
        // Copied again, so the same save can be loaded more than once.
        Character = snapshot.Character.DeepClone();
        Health = snapshot.Health;
        HitBlocks = snapshot.HitBlocks;
        Pos = snapshot.Pos;
    }

    // Private, so only Player can look inside a memento.
    private sealed class Snapshot : IPlayerMemento
    {
        public Snapshot(Character character, int health, int hitBlocks, Vector2 pos)
        {
            Character = character;
            Health = health;
            HitBlocks = hitBlocks;
            Pos = pos;
        }

        public Character Character { get; }
        public int Health { get; }
        public int HitBlocks { get; }
        public Vector2 Pos { get; }
    }
}
