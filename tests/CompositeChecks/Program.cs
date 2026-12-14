using System.Numerics;
using Isaac.DevTools;
using Isaac.Game;
using Isaac.Game.AI;
using Isaac.Game.Dungeon;
using Isaac.Game.Entities;

int checks = 0;
var world = new World();
var player = world.AddPlayer(0);
var calls = new List<string>();
var first = new RecordingAttack("first", calls);
var second = new RecordingAttack("second", calls);
var third = new RecordingAttack("third", calls);
var nested = new CompositeAttack(first, new CompositeAttack(second, new CompositeAttack(third)));
var enemy = new TestEnemy(Room.Center, new RecordingMovement(calls), nested);
var before = enemy.Pos;
enemy.Update(world, 0.25f);
Check(calls.SequenceEqual(new[] { "move", "first", "second", "third" }), "nested execution preserves movement then attack order");
Check(new[] { first, second, third }.All(a => a.Calls == 1 && a.LastSelf == enemy && a.LastTarget == player
    && a.LastWorld == world && a.LastDt == 0.25f && a.SawLanding && a.LastPos == before),
    "leaves receive the same context exactly once, after movement and before body integration");
Check(enemy.Pos != before, "body integration still happens after attacks");
calls.Clear();
nested.Attack(enemy, null, world, 0.1f);
Check(calls.SequenceEqual(new[] { "first", "second", "third" }) && third.LastTarget == null, "null target is forwarded to leaves");
var empty = new CompositeAttack();
empty.Attack(enemy, player, world, 10);
Check(empty.Children.Count == 0, "empty composite is a valid no-op");

IAttackStrategy[] input = [first];
var protectedGroup = new CompositeAttack(input);
input[0] = second;
Check(ReferenceEquals(protectedGroup.Children[0], first), "constructor defensively copies the child list");
Check(Throws<NotSupportedException>(() => ((IList<IAttackStrategy>)protectedGroup.Children).Add(third)), "children cannot be mutated through the public view");
Check(Throws<ArgumentNullException>(() => new CompositeAttack((IAttackStrategy[])null!)), "rejects null array");
Check(Throws<ArgumentException>(() => new CompositeAttack(first, null!)), "rejects null child");

var editable = new CompositeAttack(first);
editable.Add(second);
Check(editable.Children.SequenceEqual(new IAttackStrategy[] { first, second }) && ReferenceEquals(editable.GetChild(1), second), "safe management preserves child order");
Check(editable.Remove(first) && !editable.Remove(first) && ReferenceEquals(editable.GetChild(0), second), "Remove reports membership correctly");
Check(Throws<ArgumentNullException>(() => editable.Add(null!)) && Throws<ArgumentNullException>(() => editable.Remove(null!)), "management rejects null children");
Check(Throws<ArgumentOutOfRangeException>(() => editable.GetChild(3)), "invalid child index is rejected");
Check(Throws<ArgumentException>(() => editable.Add(editable)) && editable.Children.Count == 1, "self-cycle is rejected without changing group");
var descendant = new CompositeAttack(first);
var parent = new CompositeAttack(descendant);
var ancestor = new CompositeAttack(parent);
Check(Throws<ArgumentException>(() => descendant.Add(ancestor)) && descendant.Children.Count == 1, "indirect ancestor cycle is rejected");
var shared = new CompositeAttack(descendant, descendant);
Check(Throws<ArgumentException>(() => descendant.Add(shared)), "cycle detection handles multiple paths to the same group");
calls.Clear();
editable.Attack(enemy, player, world, 0);
Check(calls.SequenceEqual(new[] { "second" }), "removed children are no longer executed");
var emptyEnemyRoot = (CompositeAttack)new FlyEnemy(Room.Center, 1).Attack;
var liveView = emptyEnemyRoot.Children;
emptyEnemyRoot.Add(first);
Check(liveView.Count == 1 && ReferenceEquals(liveView[0], first), "read-only child view reflects permitted edits");

var duringExecution = new CompositeAttack();
var addCallback = new CallbackAttack(() => duringExecution.Add(first));
duringExecution.Add(addCallback);
Check(Throws<InvalidOperationException>(() => duringExecution.Attack(enemy, player, world, 0)), "adding during execution is rejected");
Check(duringExecution.Remove(addCallback), "execution guard is released after a leaf throws");
var removeCallback = new CallbackAttack(() => duringExecution.Remove(first));
duringExecution.Add(removeCallback);
Check(Throws<InvalidOperationException>(() => duringExecution.Attack(enemy, player, world, 0)), "removing during execution is rejected");
duringExecution.Remove(removeCallback);
var reenterCallback = new CallbackAttack(() => duringExecution.Attack(enemy, player, world, 0));
duringExecution.Add(reenterCallback);
Check(Throws<InvalidOperationException>(() => duringExecution.Attack(enemy, player, world, 0)), "recursive reentry is rejected");
duringExecution.Remove(reenterCallback);
duringExecution.Add(first);
calls.Clear();
duringExecution.Attack(enemy, player, world, 0);
Check(calls.SequenceEqual(new[] { "first" }), "group remains usable after rejected edits and reentry");

#if COMPOSITE_TRANSPARENT
IAttackStrategy transparentGroup = new CompositeAttack(first);
transparentGroup.Add(second);
Check(ReferenceEquals(transparentGroup.GetChild(1), second) && transparentGroup.Remove(second), "transparent interface manages composite children");
IAttackStrategy transparentLeaf = new AimedShotAttack(1, 300);
Check(Throws<NotSupportedException>(() => transparentLeaf.Add(first)), "transparent leaf rejects Add at runtime");
Check(Throws<NotSupportedException>(() => transparentLeaf.Remove(first)), "transparent leaf rejects Remove at runtime");
Check(Throws<NotSupportedException>(() => transparentLeaf.GetChild(0)), "transparent leaf rejects GetChild at runtime");
#else
Check(typeof(IAttackStrategy).GetMethod("Add") == null && typeof(IAttackStrategy).GetMethod("Remove") == null
    && typeof(IAttackStrategy).GetMethod("GetChild") == null, "safe interface excludes unsupported leaf-management operations");
#endif

var previousRoot = enemy.Attack;
enemy.Height = 48;
enemy.SetBehaviour(new RecordingMovement(calls), second);
Check(enemy.Attack is CompositeAttack && !ReferenceEquals(previousRoot, enemy.Attack)
    && enemy.Attacks.SequenceEqual(new[] { second }) && enemy.Height == 0, "SetBehaviour replaces the root and keeps the compatibility view and jump reset");
calls.Clear();
enemy.Update(world, 0.1f);
Check(calls.SequenceEqual(new[] { "move", "second" }), "old attack tree stops running after replacement");

// Real leaves keep their own Template Method timers and eligibility checks.
Array.Clear(world.Room.Rocks);
enemy.Pos = Room.TileCenter(3, 3);
player.Pos = Room.TileCenter(9, 3);
var aimed = new AimedShotAttack(1, 300);
var spray = new SpitSprayAttack(5, 1, 25, 200, 300);
var cooldownGroup = new CompositeAttack(aimed, spray);
float initialTimer = aimed.TimeLeft;
world.Tears.Clear();
cooldownGroup.Attack(enemy, null, world, 0.1f);
Check(MathF.Abs(aimed.TimeLeft - (initialTimer - 0.1f)) < 0.0001f && world.Tears.Count == 0, "composite advances each leaf timer once and preserves null-target guards");
world.Room.Rocks[6, 3] = true;
cooldownGroup.Attack(enemy, player, world, 10);
Check(world.Tears.Count == 5 && aimed.TimeLeft <= 0, "blocked aimed shot waits while spray uses default CanFire hook");
world.Room.Rocks[6, 3] = false;
cooldownGroup.Attack(enemy, player, world, 0);
Check(world.Tears.Count == 6 && aimed.TimeLeft == 1, "ready aimed shot fires after obstruction clears and resets its cooldown");
cooldownGroup.Attack(enemy, player, world, 0);
Check(world.Tears.Count == 6, "composite does not recreate or reset leaf cooldowns every frame");

world.Tears.Clear();
var ring = new CompositeAttack(new CompositeAttack(new LandingRingAttack(8, 240)));
enemy.JustLanded = false;
ring.Attack(enemy, player, world, 1);
Check(world.Tears.Count == 0, "landing leaf retains its trigger condition");
enemy.JustLanded = true;
ring.Attack(enemy, player, world, 0);
Check(world.Tears.Count == 8, "nested landing attack fires exactly one ring");

var boss = new MonstroEnemy(Room.Center, 1);
var phaseOne = boss.Attack;
Check(boss.Attacks.Count == 2 && boss.Attacks[0] is SpitSprayAttack && boss.Attacks[1] is AimedShotAttack, "boss phase one leaf order preserved");
boss.TakeDamage(boss.MaxHp * 0.6f);
var phaseTwo = boss.Attack;
Check(!ReferenceEquals(phaseOne, phaseTwo) && boss.Movement is JumpMovement
    && boss.Attacks.Count == 2 && boss.Attacks[0] is LandingRingAttack && boss.Attacks[1] is AimedShotAttack,
    "boss enrage swaps the composite with the original phase two strategies");
boss.TakeDamage(1);
Check(ReferenceEquals(phaseTwo, boss.Attack), "further damage does not reset the enraged tree");
var otherBoss = new MonstroEnemy(Room.Center, 1);
Check(!ReferenceEquals(phaseOne, otherBoss.Attack) && !ReferenceEquals(boss.Attacks[1], otherBoss.Attacks[1]), "enemies own independent attack trees and timers");

foreach (var factory in new IEnemyFactory[] { new StandardEnemyFactory(), new BossRushEnemyFactory() })
foreach (var role in Enum.GetValues<EnemyRole>())
{
    var product = factory.Create(new EnemySpawn(role, Room.Center), 1);
    Check(product.Attack is CompositeAttack && product.Attacks != null, $"{factory.GetType().Name}: {role} remains compatible");
}
var nonShooter = new FlyEnemy(Room.Center, 1);
Check(nonShooter.Attacks.Count == 0 && nonShooter.Attack is CompositeAttack, "non-shooters retain an empty attack group");
var compositeInfo = PatternCatalog.All.Single(p => p.Name == "Composite");
Check(PatternCatalog.IsInBuild(compositeInfo) && PatternCatalog.DemoFor(compositeInfo) == "composite", "Composite catalog entry and demo are discoverable");
Console.WriteLine($"Passed {checks} composite checks.");

void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"Failed: {name}");
    checks++;
}

static bool Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return true; }
    return false;
}

sealed class TestEnemy(Vector2 pos, IMovementStrategy movement, params IAttackStrategy[] attacks)
    : Enemy(EnemyKind.Gaper, pos, 1, movement, attacks);

sealed class RecordingMovement(List<string> calls) : IMovementStrategy
{
    public void Move(Enemy self, Player? target, World world, float dt)
    {
        calls.Add("move");
        self.Vel = Vector2.UnitX;
        self.JustLanded = true;
    }
}

sealed class CallbackAttack(Action callback) : IAttackStrategy
{
    public void Attack(Enemy self, Player? target, World world, float dt) => callback();
}

sealed class RecordingAttack(string name, List<string> calls) : IAttackStrategy
{
    public int Calls;
    public Enemy? LastSelf;
    public Player? LastTarget;
    public World? LastWorld;
    public float LastDt;
    public bool SawLanding;
    public Vector2 LastPos;

    public void Attack(Enemy self, Player? target, World world, float dt)
    {
        calls.Add(name);
        Calls++;
        LastSelf = self;
        LastTarget = target;
        LastWorld = world;
        LastDt = dt;
        SawLanding = self.JustLanded;
        LastPos = self.Pos;
    }
}
