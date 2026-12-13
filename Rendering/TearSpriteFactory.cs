namespace Isaac.Rendering;

/// <summary>
/// FLYWEIGHT pattern, the Flyweight Factory: hands out <see cref="TearSprite"/>s. The first request
/// for a kind of tear paints its sprite, every later one gets the same object back, so a room with
/// hundreds of tears holds only as many pictures as there are different looking tears.
/// </summary>
public sealed class TearSpriteFactory
{
    private readonly Dictionary<(byte Radius, bool FromEnemy), TearSprite> _sprites = new();

    /// <summary>How many different sprites exist.</summary>
    public int Count => _sprites.Count;

    /// <summary>Memory taken by all shared pictures together.</summary>
    public int Bytes => _sprites.Values.Sum(s => s.Bytes);

    public TearSprite Get(byte radius, bool fromEnemy)
    {
        if (!_sprites.TryGetValue((radius, fromEnemy), out var sprite))
            _sprites[(radius, fromEnemy)] = sprite = new TearSprite(radius, fromEnemy);
        return sprite;
    }
}
