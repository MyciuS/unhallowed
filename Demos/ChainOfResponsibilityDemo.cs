using Isaac.Game;
using Isaac.Game.Damage;
using Isaac.Game.Entities;
using Isaac.Game.Items;

namespace Isaac.Demos;

/// <summary>
/// CHAIN OF RESPONSIBILITY pattern demo. Sends the same boss hit (a whole heart) down the damage
/// chain again and again while the player's situation changes, so a different link deals with it
/// each time. Then swaps two links to show that the order is decided only where the chain is built.
/// </summary>
public static class ChainOfResponsibilityDemo
{
    private const int BossHit = 2; // half hearts

    public static void Run()
    {
        Console.WriteLine("CHAIN OF RESPONSIBILITY: a hit passes from link to link until one of them stops it");
        Console.WriteLine();
        Console.WriteLine("  Handler            DamageHandler: SetNext(), Handle()");
        Console.WriteLine("  Concrete handlers  GodMode -> Invulnerability -> HolyMantle -> Wafer -> Health (5 links)");
        Console.WriteLine("  Request            Hit: the player and the damage, which a link may lower");
        Console.WriteLine("  Client             World: links the chain, then only calls its first link");

        var world = new World();
        var player = world.AddPlayer(0);
        var chain = Link(new GodModeHandler(world), new InvulnerabilityHandler(), new HolyMantleHandler(),
            new WaferHandler(), new HealthHandler());

        Console.WriteLine();
        Console.WriteLine($"== The same boss hit ({BossHit} half hearts) every time ==");
        Send(chain, player, "no protection");
        Send(chain, player, "hit again at once");

        player.Invuln = 0;
        player.GiveItem(ItemKind.Wafer);
        Send(chain, player, "picked up Wafer");

        player.Invuln = 0;
        player.GiveItem(ItemKind.HolyMantle);
        Send(chain, player, "picked up Holy Mantle");

        player.Invuln = 0;
        Send(chain, player, "block used up");

        player.Invuln = 0;
        world.GodMode = true;
        Send(chain, player, "god mode on");
        world.GodMode = false;

        Console.WriteLine();
        Console.WriteLine("== Order matters: touching an enemy for 3 ticks with 3 Holy Mantles ==");
        Touch("Invulnerability before HolyMantle", new InvulnerabilityHandler(), new HolyMantleHandler(), new HealthHandler());
        Touch("HolyMantle before Invulnerability", new HolyMantleHandler(), new InvulnerabilityHandler(), new HealthHandler());
        Console.WriteLine("  Only the SetNext() calls changed. No link was edited.");
    }

    private static DamageHandler Link(params DamageHandler[] links)
    {
        for (int i = 1; i < links.Length; i++)
            links[i - 1].SetNext(links[i]);
        return links[0];
    }

    private static void Send(DamageHandler chain, Player player, string situation)
    {
        int health = player.Health;
        int blocks = player.HitBlocks;
        bool hurt = chain.Handle(new Hit(player, BossHit));
        string result = hurt ? $"reached Health, cost {health - player.Health}"
            : player.HitBlocks < blocks ? "stopped by HolyMantle"
            : player.Invuln > 0 ? "stopped by Invulnerability"
            : "stopped by GodMode";
        Console.WriteLine($"  {situation,-24}HP {health} -> {player.Health}   {result}");
    }

    private static void Touch(string order, params DamageHandler[] links)
    {
        var player = new World().AddPlayer(0);
        for (int i = 0; i < 3; i++)
            player.GiveItem(ItemKind.HolyMantle);
        var chain = Link(links);
        for (int tick = 0; tick < 3; tick++)
            chain.Handle(new Hit(player, 1));
        Console.WriteLine($"  {order}: {player.HitBlocks} of 3 blocks left");
    }
}
