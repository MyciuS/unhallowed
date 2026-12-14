using Isaac.Game;
using Isaac.Game.AI;
using Isaac.Game.Dungeon;
using Isaac.Game.Entities;

namespace Isaac.Demos;

public static class CompositeDemo
{
    public static void Run()
    {
        Console.WriteLine("COMPOSITE: an individual attack and a nested group share IAttackStrategy.");
        Console.WriteLine("  Component: IAttackStrategy");
        Console.WriteLine("  Leaves: AimedShotAttack, SpitSprayAttack, LandingRingAttack");
        Console.WriteLine("  Composite: CompositeAttack; Client: Enemy");

        var world = new World();
        var player = world.AddPlayer(0);
        player.Pos = Room.TileCenter(9, 3);
        var enemy = new MonstroEnemy(Room.TileCenter(3, 3), 1) { JustLanded = true };
        Array.Clear(world.Room.Rocks);

        var cooldownGroup = new CompositeAttack(
            new AimedShotAttack(1, 300),
            new SpitSprayAttack(5, 1, 25, 200, 300));
        var root = new CompositeAttack(cooldownGroup, new LandingRingAttack(8, 240));
        Console.WriteLine("  Tree: root -> [cooldown group -> (aimed, spray), landing ring]");
        RunAttack("Single leaf", new AimedShotAttack(1, 300), enemy, player, world);
        RunAttack("Nested composite", root, enemy, player, world);
        RunAttack("Empty composite (non-shooting enemy)", new CompositeAttack(), enemy, player, world);

        Console.WriteLine();
        var managedGroup = new CompositeAttack(new AimedShotAttack(1, 300));
        var extra = new LandingRingAttack(8, 240);
#if COMPOSITE_TRANSPARENT
        Console.WriteLine("  TRANSPARENT build: management methods are on IAttackStrategy.");
        IAttackStrategy component = managedGroup;
        component.Add(extra);
        Console.WriteLine($"  Add through interface: child 1 is {component.GetChild(1).GetType().Name}");
        Console.WriteLine($"  Remove through interface: {component.Remove(extra)}");
        IAttackStrategy leaf = new AimedShotAttack(1, 300);
        try { leaf.Add(extra); }
        catch (NotSupportedException ex) { Console.WriteLine($"  Same call on a leaf fails at runtime: {ex.Message}"); }
#else
        Console.WriteLine("  SAFE build: management methods are only on CompositeAttack.");
        managedGroup.Add(extra);
        Console.WriteLine($"  Add on composite: child 1 is {managedGroup.GetChild(1).GetType().Name}");
        Console.WriteLine($"  Remove on composite: {managedGroup.Remove(extra)}");
        Console.WriteLine("  IAttackStrategy exposes only Attack; calling Add through it would not compile.");
#endif
        try { managedGroup.Add(managedGroup); }
        catch (ArgumentException ex) { Console.WriteLine($"  Cycle rejected: {ex.Message}"); }
        Console.WriteLine("  Composite groups many attacks; Decorator wraps one IStats to change its values.");

        var boss = new MonstroEnemy(Room.Center, 1);
        Console.WriteLine($"  Monstro phase 1: {string.Join(", ", boss.Attacks.Select(a => a.GetType().Name))}");
        boss.TakeDamage(boss.MaxHp * 0.6f);
        Console.WriteLine($"  Monstro phase 2: {string.Join(", ", boss.Attacks.Select(a => a.GetType().Name))}");
        Console.WriteLine("  Strategy still selects attacks; Template Method still controls each cooldown leaf.");
    }

    private static void RunAttack(string label, IAttackStrategy attack, Enemy enemy, Player player, World world)
    {
        world.Tears.Clear();
        attack.Attack(enemy, player, world, 10f);
        Console.WriteLine($"  {label}: {world.Tears.Count} tears");
    }
}
