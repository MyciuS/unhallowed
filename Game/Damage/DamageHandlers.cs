using Isaac.Game.Entities;

namespace Isaac.Game.Damage;

// CHAIN OF RESPONSIBILITY pattern, the Concrete Handlers, in the order the World links them.

/// <summary>Stops every hit while the god mode cheat is on.</summary>
public sealed class GodModeHandler(World world) : DamageHandler
{
    public override bool Handle(Hit hit) => !world.GodMode && base.Handle(hit);
}

/// <summary>
/// Stops hits during the short safe time after the last one. Must come before the Holy Mantle:
/// touching an enemy is a new hit every tick, which would use up all blocks at once.
/// </summary>
public sealed class InvulnerabilityHandler : DamageHandler
{
    public override bool Handle(Hit hit) => hit.Player.Invuln <= 0 && base.Handle(hit);
}

/// <summary>Stops a whole hit if the player has a block left, and uses that block up.</summary>
public sealed class HolyMantleHandler : DamageHandler
{
    public override bool Handle(Hit hit)
    {
        if (hit.Player.HitBlocks <= 0)
            return base.Handle(hit);
        hit.Player.HitBlocks--;
        hit.Player.Invuln = Player.InvulnTime;
        return false;
    }
}

/// <summary>Never stops a hit, but lowers it to the most this player can lose at once before passing it on.</summary>
public sealed class WaferHandler : DamageHandler
{
    public override bool Handle(Hit hit)
    {
        hit.Damage = Math.Min(hit.Damage, hit.Player.Stats.MaxHitDamage);
        return base.Handle(hit);
    }
}

/// <summary>The end of the chain: whatever is left of the hit costs health.</summary>
public sealed class HealthHandler : DamageHandler
{
    public override bool Handle(Hit hit)
    {
        hit.Player.Health = Math.Max(0, hit.Player.Health - hit.Damage);
        hit.Player.Invuln = Player.InvulnTime;
        return true;
    }
}
