using System.Numerics;
using Isaac.Core;
using Isaac.Game;
using Isaac.Game.Dungeon;
using Isaac.Game.Entities;

namespace Isaac.Demos;

/// <summary>
/// STATE pattern demo. Runs a Monstro fight one server tick at a time and prints every state
/// change, who decided it and why, then how long the boss spent in each state.
/// </summary>
public static class StateDemo
{
    private const float Tick = Config.TickDt; // the server's simulation step
    private const float FightLength = 16f;
    private const float HitAt = 7f; // the players knock the boss below half health here

    public static void Run()
    {
        Console.WriteLine("STATE: the Monstro boss hands every frame to its current state object");
        Console.WriteLine();
        Console.WriteLine("  Context          MonstroEnemy (keeps the current state, ChangeState)");
        Console.WriteLine("  State            IMonstroState (Enter, Update)");
        Console.WriteLine("  Concrete states  Waking, Chasing, Jumping, Landing, Enraged");
        Console.WriteLine("  Each state gives the boss its movement and attack strategies and decides itself when to switch.");

        var world = new World();
        world.AddPlayer(0);
        var boss = new MonstroEnemy(Room.Center + new Vector2(-260, -80), floor: 1);

        float time = 0;
        int tearsBefore = 0;
        float highest = 0;
        int airborneTicks = 0;
        var timeIn = new Dictionary<BossPhase, float>();

        Console.WriteLine();
        Console.WriteLine("== A fight, one 1/60 s tick at a time ==");
        Console.WriteLine("    time  from     -> to        decided by           why                           tears in 'from'");
        boss.StateChanged += (from, to) =>
        {
            int tears = world.Tears.Count - tearsBefore;
            tearsBefore = world.Tears.Count;
            // The change happens inside this tick's update, so it is reported at the tick's end.
            Console.WriteLine(
                $"  {time + Tick,5:0.00}s  {from.Phase,-8} -> {to.Phase,-8}  {from.GetType().Name,-19}  {Why(from.Phase, to.Phase),-30}  {tears}");
        };

        bool hit = false;
        while (time < FightLength)
        {
            if (!hit && time >= HitAt)
            {
                boss.TakeDamage(boss.Hp - boss.MaxHp * 0.45f);
                Console.WriteLine($"  {time,5:0.00}s  -- the players hit the boss down to 45 % health --");
                hit = true;
            }

            boss.Update(world, Tick);
            timeIn[boss.Phase] = timeIn.GetValueOrDefault(boss.Phase) + Tick;
            highest = MathF.Max(highest, boss.Height);
            if (boss.Airborne) airborneTicks++;
            time += Tick;
        }

        Console.WriteLine();
        Console.WriteLine("== Time in each state ==");
        foreach (var phase in Enum.GetValues<BossPhase>().Where(p => p != BossPhase.None))
            Console.WriteLine($"  {phase,-8} {timeIn.GetValueOrDefault(phase),5:0.0} s");
        Console.WriteLine();
        Console.WriteLine($"  While Jumping the boss was Airborne for {airborneTicks * Tick:0.0} s (tears pass under it, touching it");
        Console.WriteLine($"  does not hurt) and was up to {highest:0} px above its shadow.");

        Console.WriteLine();
        Console.WriteLine("== State vs Strategy ==");
        Console.WriteLine("  Both are in this boss. A strategy (ChaseMovement, JumpMovement, AimedShotAttack...) is HOW it moves or");
        Console.WriteLine("  shoots: someone else picks it, and strategies do not know each other. A state is WHAT phase the fight is");
        Console.WriteLine("  in: it picks the strategies, and it switches to the next state by itself (time, health, landing).");
    }

    private static string Why(BossPhase from, BossPhase to) => (from, to) switch
    {
        (BossPhase.Waking, BossPhase.Chasing) => "woke up after 1 s",
        (BossPhase.Chasing, BossPhase.Jumping) => "chased long enough, leaps",
        (BossPhase.Chasing, BossPhase.Enraged) => "health below 50 %",
        (BossPhase.Jumping, BossPhase.Landing) => "1 s in the air is over",
        (BossPhase.Landing, BossPhase.Chasing) => "recovered, health >= 50 %",
        (BossPhase.Landing, BossPhase.Enraged) => "recovered, health below 50 %",
        (BossPhase.Enraged, BossPhase.Jumping) => "bounced long enough, leaps",
        _ => "",
    };
}
