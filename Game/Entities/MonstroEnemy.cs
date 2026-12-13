using System.Numerics;
using Isaac.Game.AI;

namespace Isaac.Game.Entities;

/// <summary>
/// STATE pattern, the Context: the Monstro boss. What it does depends on the phase of the fight it is
/// in, so instead of a <c>switch</c> over flags it keeps one <see cref="IMonstroState"/> object. The
/// state picks the strategies the boss moves and attacks with, and decides on its own when to move on
/// to the next state (see <see cref="ChangeState"/>), so the boss never needs to know the order of the fight.
/// </summary>
public class MonstroEnemy : Enemy
{
    /// <summary>Below this share of its health the boss enrages.</summary>
    public const float EnrageAt = 0.5f;

    public MonstroEnemy(Vector2 pos, int floor)
        : base(EnemyKind.Monstro, pos, floor, new StandStillMovement())
    {
        State = new MonstroWakingState();
        State.Enter(this);
    }

    public IMonstroState State { get; private set; }

    /// <summary>Raised after every change, with the old and the new state (used by the demo).</summary>
    public event Action<IMonstroState, IMonstroState>? StateChanged;

    public bool BelowEnrageHealth => Hp < MaxHp * EnrageAt;

    public override bool Airborne => State.Airborne;
    public override BossPhase Phase => State.Phase;

    /// <summary>Switches to <paramref name="next"/>. Called by the states themselves.</summary>
    public void ChangeState(IMonstroState next)
    {
        var previous = State;
        State = next;
        next.Enter(this);
        StateChanged?.Invoke(previous, next);
    }

    protected override void Act(World world, Player? target, float dt)
    {
        base.Act(world, target, dt);
        State.Update(this, dt);
    }
}
