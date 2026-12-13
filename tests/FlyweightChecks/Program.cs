using Isaac.Rendering;

int checks = 0;

var factory = new TearSpriteFactory();
var enemy = factory.Get(8, fromEnemy: true);
Check(ReferenceEquals(enemy, factory.Get(8, fromEnemy: true)), "the same look gives the same object");
Check(!ReferenceEquals(enemy, factory.Get(8, fromEnemy: false)), "players' and enemies' tears look different");
Check(!ReferenceEquals(enemy, factory.Get(9, fromEnemy: true)), "another radius is another sprite");
Check(factory.Count == 3, "one sprite per look");

for (int i = 0; i < 5_000; i++)
    factory.Get((byte)(6 + i % 6), fromEnemy: true);
Check(factory.Count == 7, "5,000 tears of 6 sizes add only the 4 sizes that were missing");
Check(factory.Bytes == factory.Count * 4 * Average(), "the factory reports the size of its pictures");
Check(enemy is { Radius: 8, FromEnemy: true, Width: 18 } && enemy.Height >= 8 + 1 + 14 + 4, "the picture fits the drop and its shadow");

long before = GC.GetAllocatedBytesForCurrentThread();
for (int i = 0; i < 1_000; i++)
    factory.Get(8, fromEnemy: true);
Check(GC.GetAllocatedBytesForCurrentThread() == before, "getting a sprite that exists allocates nothing");

Check(new TearSpriteFactory().Get(0, fromEnemy: true).Bytes > 0, "a tear rounded down to radius 0 still has a picture");

Console.WriteLine($"Passed {checks} flyweight checks.");

// Pixels per sprite on average, counted from the sprites themselves.
double Average()
{
    var all = Enumerable.Range(6, 6).Select(r => factory.Get((byte)r, true)).Append(factory.Get(8, false));
    return all.Average(s => (double)(s.Width * s.Height));
}

void Check(bool ok, string what)
{
    checks++;
    if (!ok) throw new Exception("Check failed: " + what);
}
