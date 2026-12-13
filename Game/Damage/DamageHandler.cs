using Isaac.Game.Entities;

namespace Isaac.Game.Damage;

/// <summary>CHAIN OF RESPONSIBILITY pattern, the Request: one hit on its way to a player.</summary>
public sealed class Hit(Player player, int damage)
{
    public Player Player { get; } = player;

    /// <summary>In half hearts. A link may lower it before passing the hit on.</summary>
    public int Damage { get; set; } = damage;
}

/// <summary>
/// CHAIN OF RESPONSIBILITY pattern, the Handler: one rule about getting hurt. A link either stops
/// the hit by returning without calling the base method, or passes it on, changed or not, by
/// calling it. No link knows which one comes next, so rules can be added, removed and reordered
/// where the chain is put together, without editing the other links.
/// </summary>
public abstract class DamageHandler
{
    private DamageHandler? _next;

    /// <returns><paramref name="next"/>, so a whole chain can be linked in one statement.</returns>
    public DamageHandler SetNext(DamageHandler next)
    {
        _next = next;
        return next;
    }

    /// <returns>True if the hit got through and cost the player health.</returns>
    public virtual bool Handle(Hit hit) => _next?.Handle(hit) ?? false;
}
