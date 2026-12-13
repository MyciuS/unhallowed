using System.Diagnostics;
using System.Numerics;
using Isaac.Core;
using Isaac.Net;
using Isaac.Rendering;
using Raylib_cs;

namespace Isaac.Demos;

/// <summary>
/// FLYWEIGHT pattern demo. Shows that equal tears share one <see cref="TearSprite"/>, then measures
/// memory and speed with the shared sprites against a sprite of its own for every tear.
/// </summary>
public static class FlyweightDemo
{
    private const int Runs = 7;         // every time is the median of this many runs
    private const int DrawnTears = 1000;
    private const int Frames = 60;

    public static void Run()
    {
        Console.WriteLine("FLYWEIGHT: tears that look the same share one sprite");
        Console.WriteLine();
        Console.WriteLine("  Flyweight          TearSprite (picture, radius, whose tear: intrinsic, never changes)");
        Console.WriteLine("  Flyweight factory  TearSpriteFactory (one sprite per radius and side)");
        Console.WriteLine("  Extrinsic state    TearView.X, Y (where this tear is), passed to Draw(position)");
        Console.WriteLine("  Client             Renderer");

        ShowSharing();
        MeasureCreation();
        MeasureDrawing();
    }

    private static void ShowSharing()
    {
        var factory = new TearSpriteFactory();
        var a = factory.Get(8, fromEnemy: true);
        var b = factory.Get(8, fromEnemy: true);
        var c = factory.Get(8, fromEnemy: false);
        Console.WriteLine();
        Console.WriteLine("== Same look, same object ==");
        Console.WriteLine($"  enemy tear r=8 and enemy tear r=8:   same sprite = {ReferenceEquals(a, b)}");
        Console.WriteLine($"  enemy tear r=8 and player tear r=8:  same sprite = {ReferenceEquals(a, c)}");
        Console.WriteLine($"  one r=8 sprite is {a.Width} x {a.Height} px = {a.Bytes} bytes; sprites in the factory: {factory.Count}");
    }

    private static void MeasureCreation()
    {
        Console.WriteLine();
        Console.WriteLine("== Memory and time to get a sprite for every tear ==");
        Console.WriteLine("     tears |  without: sprites      memory       time |  with: sprites    memory       time |  memory saved");
        // Warm up, so the first row is not measured with unoptimised code.
        Measure(2_000, new TearSprite[2_000], shared: false);
        Measure(2_000, new TearSprite[2_000]);
        foreach (int count in new[] { 10, 100, 1_000, 10_000 })
        {
            var sprites = new TearSprite[count];
            var without = Measure(count, sprites, shared: false);
            var with = Measure(count, sprites);
            Console.WriteLine(
                $"  {count,8:N0} |  {without.Sprites,16:N0} {Kb(without.Bytes),11} {Ms(without.Time),10} |  " +
                $"{with.Sprites,13:N0} {Kb(with.Bytes),9} {Ms(with.Time),10} |  {1 - with.Bytes / (double)without.Bytes,10:P1}");
        }
        Console.WriteLine("  The tears are the same mix in both columns: player tears r=8, enemy tears r=6..11.");
        Console.WriteLine("  Memory is every byte .NET allocated for the sprites and the factory; the array of references is not counted.");
    }

    private static (int Sprites, long Bytes, double Time) Measure(int count, TearSprite[] sprites, bool shared = true)
    {
        var tears = Tears(count);
        var times = new double[Runs];
        long bytes = 0;
        for (int run = 0; run < Runs; run++)
        {
            Array.Clear(sprites);
            GC.Collect(); // leftovers of the previous run must not be collected inside the timed part
            long before = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            var factory = new TearSpriteFactory();
            for (int i = 0; i < count; i++)
                sprites[i] = shared
                    ? factory.Get(tears[i].Radius, tears[i].FromEnemy)
                    : new TearSprite(tears[i].Radius, tears[i].FromEnemy);
            times[run] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        }
        int different = sprites.Distinct(ReferenceEqualityComparer.Instance).Count();
        return (different, bytes, Median(times));
    }

    /// <summary>The sprites only pay off if drawing them is fast too, so this draws real frames in a hidden window.</summary>
    private static void MeasureDrawing()
    {
        Console.WriteLine();
        Console.WriteLine($"== Time to draw a frame with {DrawnTears:N0} tears ==");
        // Run from the F6 console: Raylib has one window per process, and the game already owns it.
        if (Raylib.IsWindowReady())
        {
            Console.WriteLine("  skipped, the game window is open: run it from a terminal (--demo flyweight)");
            return;
        }
        Raylib.SetTraceLogLevel(TraceLogLevel.None);
        Raylib.SetConfigFlags(ConfigFlags.HiddenWindow);
        Raylib.InitWindow(Config.ScreenW, Config.ScreenH, "Flyweight demo");
        if (!Raylib.IsWindowReady())
        {
            Console.WriteLine("  skipped, there is no display");
            return;
        }

        var tears = Tears(DrawnTears);
        var own = tears.Select(t => new TearSprite(t.Radius, t.FromEnemy)).ToArray();
        var factory = new TearSpriteFactory();

        double circles = FrameTime(() =>
        {
            foreach (var t in tears) DrawCircles(t);
        });
        double ownSprites = FrameTime(() =>
        {
            for (int i = 0; i < tears.Length; i++) own[i].Draw(new Vector2(tears[i].X, tears[i].Y));
        });
        double sharedSprites = FrameTime(() =>
        {
            foreach (var t in tears) factory.Get(t.Radius, t.FromEnemy).Draw(new Vector2(t.X, t.Y));
        });
        foreach (var sprite in own) sprite.Unload();
        foreach (var t in tears) factory.Get(t.Radius, t.FromEnemy).Unload();
        Raylib.CloseWindow();

        Console.WriteLine($"  before: 3 circles per tear       {Ms(circles)}");
        Console.WriteLine($"  a sprite of its own per tear     {Ms(ownSprites)}   ({own.Length:N0} textures, {Kb(own.Sum(s => (long)s.Bytes))} on the graphics card)");
        Console.WriteLine($"  flyweight: shared sprites        {Ms(sharedSprites)}   ({factory.Count} textures, {Kb(factory.Bytes)})");
    }

    private static double FrameTime(Action draw)
    {
        var times = new double[Frames];
        // The first frames upload the textures, so they are drawn but not counted.
        for (int frame = -10; frame < Frames; frame++)
        {
            long start = Stopwatch.GetTimestamp();
            Raylib.BeginDrawing();
            Raylib.ClearBackground(Renderer.Background);
            draw();
            Raylib.EndDrawing();
            if (frame >= 0) times[frame] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
        return Median(times);
    }

    /// <summary>How the renderer drew a tear before the pattern.</summary>
    private static void DrawCircles(TearView t)
    {
        var pos = new Vector2(t.X, t.Y);
        Raylib.DrawCircleV(pos + new Vector2(0, t.Radius + 6), t.Radius * 0.6f, new Color(0, 0, 0, 50));
        Raylib.DrawCircleV(pos, t.Radius, t.FromEnemy ? new Color(200, 40, 40, 255) : new Color(150, 200, 255, 255));
        Raylib.DrawCircleV(pos - new Vector2(t.Radius * 0.3f), t.Radius * 0.35f, new Color(255, 255, 255, 150));
    }

    /// <summary>The same tears every time: a third from players, the rest in the sizes Monstro spits.</summary>
    private static TearView[] Tears(int count)
    {
        var random = new Random(1);
        return Enumerable.Range(0, count).Select(i => new TearView
        {
            X = (short)random.Next(Config.ScreenW),
            Y = (short)random.Next(Config.ScreenH),
            FromEnemy = i % 3 != 0,
            Radius = (byte)(i % 3 == 0 ? 8 : random.Next(6, 12)),
        }).ToArray();
    }

    private static double Median(double[] values)
    {
        Array.Sort(values);
        return values[values.Length / 2];
    }

    private static string Kb(long bytes) => $"{bytes / 1024.0:N1} KB";
    private static string Ms(double ms) => $"{ms:N3} ms";
}
