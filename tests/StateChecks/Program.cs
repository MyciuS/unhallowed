using System.Numerics;
using Isaac.Game;
using Isaac.Game.Dungeon;
using Isaac.Game.Entities;

const float Dt = 1f / 60;
int checks = 0;

// A whole fight: every state is reached, and only through the transitions of the state diagram.
var allowed = new HashSet<(BossPhase, BossPhase)>
{
    (BossPhase.Waking, BossPhase.Chasing),
    (BossPhase.Chasing, BossPhase.Jumping),
    (BossPhase.Chasing, BossPhase.Enraged),
    (BossPhase.Jumping, BossPhase.Landing),
    (BossPhase.Landing, BossPhase.Chasing),
    (BossPhase.Landing, BossPhase.Enraged),
    (BossPhase.Enraged, BossPhase.Jumping),
};
var seen = new HashSet<(BossPhase, BossPhase)>();
var (world, player, boss) = NewFight();
boss.StateChanged += (from, to) => seen.Add((from.Phase, to.Phase));

Check(boss.Phase == BossPhase.Waking && !boss.Airborne, "the boss starts by waking up");
var start = boss.Pos;
RunUntil(BossPhase.Chasing, 1.1f);
Check(boss.Pos == start && world.Tears.Count == 0, "it neither moves nor shoots while waking up");

float distance = Vector2.Distance(boss.Pos, player.Pos);
Run(0.5f);
Check(Vector2.Distance(boss.Pos, player.Pos) < distance, "it walks at the player while chasing");

RunUntil(BossPhase.Jumping, 4f);
int tears = world.Tears.Count;
var target = player.Pos;
Run(0.5f);
Check(boss is { Airborne: true, Height: > 100 }, "it is high in the air halfway through the jump");
RunUntil(BossPhase.Landing, 1f);
Check(boss is { Airborne: false, Height: 0 }, "it is on the ground after landing");
Check(world.Tears.Count - tears == 10, "it fires one ring of 10 tears when it lands");
Check(Vector2.Distance(boss.Pos, target) < 60, "it lands where the player stood");

RunUntil(BossPhase.Chasing, 1f);
Check(true, "above half health it goes back to chasing");
RunUntil(BossPhase.Landing, 6f);
boss.TakeDamage(boss.MaxHp * 0.6f);
RunUntil(BossPhase.Enraged, 1f);
Check(true, "below half health it goes from landing to enraged");
RunUntil(BossPhase.Jumping, 5f);
tears = world.Tears.Count;
RunUntil(BossPhase.Landing, 2f);
Check(world.Tears.Count - tears == 16, "the enraged boss lands with a bigger ring");

(world, player, boss) = NewFight();
boss.StateChanged += (from, to) => seen.Add((from.Phase, to.Phase));
RunUntil(BossPhase.Chasing, 1.1f);
boss.TakeDamage(boss.MaxHp * 0.6f);
Run(Dt);
Check(boss.Phase == BossPhase.Enraged, "below half health it goes from chasing straight to enraged");
Check(seen.SetEquals(allowed), "the fight uses exactly the 7 transitions of the state diagram");

// The world: a boss in the air cannot be hit and does not hurt.
(world, player, boss) = NewFight();
world.Enemies.Add(boss);
world.Room.Cleared = false;
boss.ChangeState(new MonstroJumpingState(10, 240f));
boss.Pos = player.Pos;
float hp = boss.Hp;
int health = player.Health;
world.SpawnTear(boss.Pos, Vector2.Zero, 5, 8, 1, fromEnemy: false);
world.Update(Dt);
Check(boss.Hp == hp && world.Tears.Count == 1, "player tears pass under a jumping boss");
Check(player.Health == health, "a jumping boss does not hurt the player under it");
Check(world.BuildSnapshot().Enemies[0].Phase == BossPhase.Jumping, "the snapshot carries the state to the clients");
boss.ChangeState(new MonstroLandingState());
world.Update(Dt);
Check(boss.Hp < hp, "the same tear hits it on the ground");
Check(player.Health < health, "touching it on the ground hurts");
Check(new GaperEnemy(Vector2.Zero, 1) is { Phase: BossPhase.None, Airborne: false }, "regular enemies have no boss state");

Console.WriteLine($"Passed {checks} state checks.");

static (World, Player, MonstroEnemy) NewFight()
{
    var world = new World();
    var player = world.AddPlayer(0);
    player.Pos = Room.Center;
    return (world, player, new MonstroEnemy(Room.Center + new Vector2(-260, -80), 1));
}

void Run(float seconds)
{
    for (float t = 0; t < seconds; t += Dt)
        boss.Update(world, Dt);
}

void RunUntil(BossPhase phase, float atMost)
{
    for (float t = 0; boss.Phase != phase; t += Dt)
    {
        if (t > atMost)
            throw new Exception($"Not {phase} after {atMost} s, still {boss.Phase}");
        boss.Update(world, Dt);
    }
}

void Check(bool ok, string what)
{
    checks++;
    if (!ok) throw new Exception("Check failed: " + what);
}
