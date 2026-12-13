using Isaac.Game;
using Isaac.Game.Entities;
using Isaac.Game.Items;

namespace Isaac.Demos;

/// <summary>
/// MEMENTO pattern demo. Saves a player, changes them, then loads the save,
/// the same as the Save/Load player buttons in the dev console.
/// </summary>
public static class MementoDemo
{
    public static void Run()
    {
        Console.WriteLine("MEMENTO: save a player and load them back later");
        Console.WriteLine();
        Console.WriteLine("  Originator  Player: Save() and Restore()");
        Console.WriteLine("  Memento     IPlayerMemento (the data is in a private class inside Player)");
        Console.WriteLine("  Caretaker   DevConsole (F6 > Cheats > Save/Load player), and this demo");

        var world = new World();
        var player = world.AddPlayer(0);
        Console.WriteLine();
        Show("start", player);

        IPlayerMemento save = player.Save();
        Show("saved", player);

        player.GiveItem(ItemKind.DamageUp);
        player.GiveItem(ItemKind.SpeedUp);
        player.Health = 1;
        Show("picked up 2 items, got hurt", player);

        player.Restore(save);
        Show("loaded the save", player);

        player.Health = 2;
        player.Restore(save);
        Show("got hurt, loaded the save again", player);
    }

    private static void Show(string step, Player player)
    {
        Console.WriteLine(
            $"  {step,-32} HP {player.Health,2}/{player.Stats.MaxHealth,-2}  DMG {player.Stats.Damage,4:0.0}" +
            $"  SPEED {player.Stats.Speed,3:0}  ITEMS {player.Items.Count}");
    }
}
