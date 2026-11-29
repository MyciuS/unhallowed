using Isaac.Core;
using Isaac.Game.Items;

namespace Isaac.Game.Characters;

/// <summary>
/// PROTOTYPE pattern, the Concrete Prototype: a playable character's starting loadout.
/// Characters differ only in data (stats and starting items), so instead of one subclass per
/// character, each character is a configured instance that new players are cloned from.
/// A clone becomes the player's own live loadout: picking up items wraps its <see cref="Stats"/>
/// in a decorator (DECORATOR pattern) and adds to its <see cref="Items"/>, which is why a clone
/// must not share them.
/// </summary>
public sealed class Character : IPrototype<Character>
{
    public Character(string name, IStats stats)
        : this(name, stats, new List<ItemKind>())
    {
    }

    /// <summary>
    /// Copy constructor: a deep copy of <paramref name="original"/>. Unlike <see cref="DeepClone"/>
    /// the caller has to know the concrete class, so it cannot copy through <see cref="IPrototype{T}"/>.
    /// </summary>
    public Character(Character original)
        : this(original.Name, original.Stats.DeepClone(), new List<ItemKind>(original.Inventory))
    {
    }

    /// <summary>Rebuilds a character from parts whose item effects are already in <paramref name="stats"/>.</summary>
    internal Character(string name, IStats stats, List<ItemKind> items)
    {
        Name = name;
        Stats = stats;
        Items = items;
    }

    public string Name { get; }
    public IStats Stats { get; private set; }
    public List<ItemKind> Items { get; }

    /// <summary>Iterates the item List in acquisition order without exposing it to traversal clients.</summary>
    public InventoryCollection Inventory => new(Items);

    public void AddItem(ItemKind item)
    {
        Stats = ItemCatalog.Decorate(item, Stats);
        Items.Add(item);
    }

    /// <summary>Copies the fields as they are: the clone shares this character's Stats and Items.</summary>
    public Character ShallowClone() => (Character)MemberwiseClone();

    /// <summary>
    /// Also copies the Stats (every decorator layer) and the item list. The name is shared on purpose: strings are
    /// immutable, so no one can change it through either copy.
    /// </summary>
    public Character DeepClone() => new(this);
}
