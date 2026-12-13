using System.Numerics;
using Isaac.Core;
using Isaac.Game.AI;

namespace Isaac.Game.Entities;

/// <summary>
/// Which state the boss is in, as plain data for the snapshot, the renderer and the HUD. The
/// behaviour and the transitions live in the <see cref="IMonstroState"/> classes, not here.
/// </summary>
public enum BossPhase : byte
{
    None, // not a boss
    Waking,
    Chasing,
    Jumping,
    Landing,
    Enraged,
}

/// <summary>
/// STATE pattern, the State: one phase of the Monstro fight. On entering, a state gives the boss the
/// movement and attack strategies for that phase (<see cref="Enemy.SetBehaviour"/>). After that it only
/// watches the time, the boss's health and whether it has landed, to decide when to switch to the next state.
/// <code>
/// Waking -> Chasing -> Jumping -> Landing -> Chasing ...
///              |                     |
///              +--- below half hp ---+--> Enraged -> Jumping -> Landing -> Enraged ...
/// </code>
/// </summary>
public interface IMonstroState
{
    BossPhase Phase { get; }

    /// <summary>In the air: tears pass under the boss and touching it does not hurt.</summary>
    bool Airborne => false;

    /// <summary>Runs once when the boss switches to this state.</summary>
    void Enter(MonstroEnemy boss);

    /// <summary>Runs every frame after the boss has moved and attacked. Switches state when it is time.</summary>
    void Update(MonstroEnemy boss, float dt);
}

/// <summary>Concrete State: has just been woken up by the players entering. Stands still for a moment so they can step in.</summary>
public sealed class MonstroWakingState : IMonstroState
{
    public const float Duration = 1f;

    private float _left = Duration;

    public BossPhase Phase => BossPhase.Waking;

    public void Enter(MonstroEnemy boss) => boss.SetBehaviour(new StandStillMovement());

    public void Update(MonstroEnemy boss, float dt)
    {
        _left -= dt;
        if (_left <= 0)
            boss.ChangeState(new MonstroChasingState());
    }
}

/// <summary>Concrete State: walks at the nearest player and spits at them, then jumps. Enrages below half health.</summary>
public sealed class MonstroChasingState : IMonstroState
{
    private float _left = 2.5f + Random.Shared.NextSingle();

    public BossPhase Phase => BossPhase.Chasing;

    public void Enter(MonstroEnemy boss) =>
        boss.SetBehaviour(
            new ChaseMovement(),
            new SpitSprayAttack(count: 10, cooldown: 1.6f, spreadDegrees: 25f, minSpeed: 200f, maxSpeed: 360f),
            new AimedShotAttack(1.1f, 360f));

    public void Update(MonstroEnemy boss, float dt)
    {
        _left -= dt;
        if (boss.BelowEnrageHealth)
            boss.ChangeState(new MonstroEnragedState());
        else if (_left <= 0)
            boss.ChangeState(new MonstroJumpingState(ringTears: 10, ringSpeed: 240f));
    }
}

/// <summary>
/// Concrete State: leaps at the spot where the target stands when it takes off and fires a ring of
/// tears on touchdown. In the air it cannot be hit and does not hurt. Ends when the boss has landed.
/// </summary>
public sealed class MonstroJumpingState(int ringTears, float ringSpeed) : IMonstroState
{
    public const float AirTime = 1f;
    public const float JumpHeight = 120f;

    public BossPhase Phase => BossPhase.Jumping;
    public bool Airborne => true;

    public void Enter(MonstroEnemy boss) =>
        boss.SetBehaviour(
            new JumpMovement(restTime: 0f, AirTime, maxDistance: Config.RoomW, JumpHeight),
            new LandingRingAttack(ringTears, ringSpeed));

    public void Update(MonstroEnemy boss, float dt)
    {
        if (boss.JustLanded)
            boss.ChangeState(new MonstroLandingState());
    }
}

/// <summary>
/// Concrete State: recovers from the jump. Stands still for a moment, which is the players' chance to
/// hit it. Goes back to chasing, or to <see cref="MonstroEnragedState"/> below half health.
/// </summary>
public sealed class MonstroLandingState : IMonstroState
{
    public const float Recovery = 0.6f;

    private float _left = Recovery;

    public BossPhase Phase => BossPhase.Landing;

    public void Enter(MonstroEnemy boss) => boss.SetBehaviour(new StandStillMovement());

    public void Update(MonstroEnemy boss, float dt)
    {
        _left -= dt;
        if (_left <= 0)
            boss.ChangeState(boss.BelowEnrageHealth ? new MonstroEnragedState() : new MonstroChasingState());
    }
}

/// <summary>Concrete State: the second half of the fight. Bounces around the room shooting faster, then jumps.</summary>
public sealed class MonstroEnragedState : IMonstroState
{
    private float _left = 3.5f + Random.Shared.NextSingle();

    public BossPhase Phase => BossPhase.Enraged;

    public void Enter(MonstroEnemy boss) =>
        boss.SetBehaviour(
            new BounceMovement(1.6f),
            new SpitSprayAttack(count: 14, cooldown: 1.4f, spreadDegrees: 35f, minSpeed: 220f, maxSpeed: 380f),
            new AimedShotAttack(0.8f, 380f));

    public void Update(MonstroEnemy boss, float dt)
    {
        _left -= dt;
        if (_left <= 0)
            boss.ChangeState(new MonstroJumpingState(ringTears: 16, ringSpeed: 300f));
    }
}
