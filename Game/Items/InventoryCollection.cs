using System.Collections;

namespace Isaac.Game.Items;

/// <summary>ITERATOR aggregate: exposes an item List through the same IEnumerable contract as rooms and history.</summary>
public sealed class InventoryCollection(List<ItemKind> items) : IEnumerable<ItemKind>
{
    private readonly List<ItemKind> _items = items ?? throw new ArgumentNullException(nameof(items));

    public IEnumerator<ItemKind> GetEnumerator() => new InventoryIterator(_items);

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>Traverses a private List snapshot in acquisition order; later inventory changes do not affect it.</summary>
public sealed class InventoryIterator : IEnumerator<ItemKind>
{
    private readonly List<ItemKind> _items;
    private int _index = -1;

    internal InventoryIterator(List<ItemKind> items) => _items = new List<ItemKind>(items);

    public ItemKind Current => _index >= 0 && _index < _items.Count
        ? _items[_index]
        : throw new InvalidOperationException("The iterator is not positioned on an item.");

    object IEnumerator.Current => Current;

    public bool MoveNext()
    {
        if (_index < _items.Count) _index++;
        return _index < _items.Count;
    }

    public void Reset() => _index = -1;

    public void Dispose() => _index = _items.Count;
}
