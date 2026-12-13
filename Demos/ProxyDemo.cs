using Isaac.Game;

namespace Isaac.Demos;

/// <summary>
/// PROXY pattern demo. Players join a <see cref="WorldProxy"/> one by one, and the real
/// <see cref="World"/> is only created when the second one is in.
/// </summary>
public static class ProxyDemo
{
    public static void Run()
    {
        Console.WriteLine("PROXY: the host uses a WorldProxy, which creates the World when 2 players are connected");
        Console.WriteLine();
        Console.WriteLine("  Subject       IGameWorld");
        Console.WriteLine("  Real subject  World: building it generates a whole floor");
        Console.WriteLine("  Proxy         WorldProxy: remembers who joined, creates the World when enough did");
        Console.WriteLine("  Client        HostSession, and this demo");

        // The client only sees an IGameWorld, so it works the same before and after the match starts.
        var proxy = new WorldProxy(playersToStart: 2);
        IGameWorld world = proxy;

        Console.WriteLine();
        Console.WriteLine("== P1 connects ==");
        world.AddPlayer(0);
        Show(proxy);

        Console.WriteLine();
        Console.WriteLine("== P2 connects ==");
        world.AddPlayer(1);
        Show(proxy);

        Console.WriteLine();
        Console.WriteLine("== Both leave ==");
        world.RemovePlayer(0);
        world.RemovePlayer(1);
        Show(proxy);
    }

    private static void Show(WorldProxy proxy)
    {
        var s = proxy.BuildSnapshot();
        Console.WriteLine(proxy.Started
            ? $"  World created: floor {s.Floor}, {s.Players.Count} players in a {s.RoomKind} room"
            : $"  No World yet: waiting for players ({s.PlayersJoined}/{s.PlayersNeeded})");
    }
}
