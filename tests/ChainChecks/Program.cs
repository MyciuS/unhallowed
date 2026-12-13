using Isaac.Demos;
using Isaac.DevTools;
using Isaac.Game;
using Isaac.Game.Commands;
using Isaac.Game.Entities;
using Isaac.Game.Items;

// Everything goes through World.Update, so this checks the chain the game really uses.
int checks = 0;

Check(HealthLostToBoss() == 2, "touching a boss costs a whole heart");
Check(HealthLostToBoss(ItemKind.Wafer) == 1, "Wafer lowers it to half a heart");
Check(HealthLostToBoss(ItemKind.HolyMantle) == 0, "Holy Mantle blocks it");

{
    var (world, player) = TouchingBoss();
    player.GiveItem(ItemKind.HolyMantle);
    player.GiveItem(ItemKind.HolyMantle);
    Check(player.HitBlocks == 2, "two Mantles give two blocks");
    world.Update(0.01f);
    world.Update(0.01f);
    Check(player.HitBlocks == 1 && player.Health == 6, "a block gives safe time, so contact uses one block, not one per tick");
    Check(world.BuildSnapshot().Players[0].Shielded, "clients are told a block is left");

    player.Invuln = 0;
    world.Update(0.01f);
    player.Invuln = 0;
    world.Update(0.01f);
    Check(player.HitBlocks == 0 && player.Health == 4, "without blocks the hit costs health");
    Check(!world.BuildSnapshot().Players[0].Shielded, "clients are told there is no block left");

    world.SkipToNextFloor();
    Check(player.HitBlocks == 2, "a new room refills every block");
}

{
    var (world, player) = TouchingBoss();
    world.GodMode = true;
    player.GiveItem(ItemKind.HolyMantle);
    world.Update(0.01f);
    Check(player.Health == 6 && player.HitBlocks == 1, "god mode stops the hit before the Mantle is used");
}

{
    var (world, player) = TouchingBoss();
    player.Health = 1;
    world.Update(0.01f);
    Check(player.Health == 0 && world.GameOver, "health stops at 0 and the game ends");
}

{
    var (world, player) = TouchingBoss();
    var partner = world.AddPlayer(1);
    player.GiveItem(ItemKind.HolyMantle);
    player.Health = 0;
    partner.Pos = new(40, 40);
    world.Update(0.01f);
    Check(player.HitBlocks == 1, "a dead player's block is not used up");
}

{
    var (world, player) = TouchingBoss();
    var history = new CommandHistory();
    player.GiveItem(ItemKind.HolyMantle);
    world.Update(0.01f);
    history.Execute(new GiveItemCommand(world, player, ItemKind.HolyMantle));
    Check(player.HitBlocks == 1 && player.Stats.HitBlocks == 2, "a second Mantle adds one block without refilling the first");
    history.Undo();
    Check(player.HitBlocks == 0 && player.Stats.HitBlocks == 1, "undo takes the block back");
    history.Redo();
    Check(player.HitBlocks == 1 && player.Stats.HitBlocks == 2, "redo gives it again");
}

foreach (var item in ItemCatalog.All)
    Check(ItemCatalog.Name(item).Length > 0 && ItemCatalog.Decorate(item, new BaseStats()) is StatsDecorator, $"{item} has a decorator");

Check(PatternCatalog.IsInBuild(PatternCatalog.All.Single(p => p.Name == "Chain of Responsibility")), "in the pattern catalog");
Check(PatternDemos.Names.Contains("chain-of-responsibility"), "demo is registered");

Console.WriteLine($"Passed {checks} chain checks.");

int HealthLostToBoss(params ItemKind[] items)
{
    var (world, player) = TouchingBoss();
    foreach (var item in items)
        player.GiveItem(item);
    int before = player.Health;
    world.Update(0.01f);
    return before - player.Health;
}

static (World World, Player Player) TouchingBoss()
{
    var world = new World();
    var player = world.AddPlayer(0);
    world.Enemies.Add(new MonstroEnemy(player.Pos, 1));
    return (world, player);
}

void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"Failed: {name}");
    checks++;
}
