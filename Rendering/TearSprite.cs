using System.Numerics;
using Raylib_cs;

namespace Isaac.Rendering;

/// <summary>
/// FLYWEIGHT pattern, the Flyweight: the picture of one kind of tear (a shaded drop with its shadow).
/// Everything stored here is intrinsic state: it depends only on the radius and on who shot the tear,
/// never changes, and is shared by every tear that looks like this. Where a tear is right now is
/// extrinsic state: it stays in the <see cref="Net.TearView"/> and is passed to <see cref="Draw"/>.
/// Get instances from a <see cref="TearSpriteFactory"/>, not from the constructor.
/// </summary>
public sealed class TearSprite
{
    private const int Samples = 4; // per pixel and axis, for smooth edges

    private static readonly Vector3 Blue = new(150, 200, 255);
    private static readonly Vector3 Red = new(200, 40, 40);

    private readonly Color[] _pixels;
    private readonly Vector2 _centre; // of the drop, in the picture
    private Texture2D? _texture;      // the same pixels on the graphics card

    internal TearSprite(byte radius, bool fromEnemy)
    {
        Radius = radius;
        FromEnemy = fromEnemy;
        float shadowRadius = radius * 0.6f;
        Width = radius * 2 + 2;
        // The shadow hangs below the drop: its centre is radius + 6 under the drop's centre.
        Height = (int)MathF.Ceiling(radius + 1 + MathF.Max(radius, radius + 6 + shadowRadius) + 1);
        _centre = new Vector2(radius + 1, radius + 1);
        _pixels = Paint(shadowRadius);
    }

    public byte Radius { get; }
    public bool FromEnemy { get; }
    public int Width { get; }
    public int Height { get; }

    /// <summary>Size of the picture in memory.</summary>
    public int Bytes => _pixels.Length * 4;

    /// <summary>Draws the shared picture at <paramref name="position"/>, the extrinsic state of one tear.</summary>
    public void Draw(Vector2 position)
    {
        _texture ??= Upload();
        Raylib.DrawTextureV(_texture.Value, position - _centre, Color.White);
    }

    /// <summary>Frees the copy on the graphics card. The next <see cref="Draw"/> uploads it again.</summary>
    public void Unload()
    {
        if (_texture is { } texture)
            Raylib.UnloadTexture(texture);
        _texture = null;
    }

    private Color[] Paint(float shadowRadius)
    {
        var pixels = new Color[Width * Height];
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
        {
            var rgb = Vector3.Zero;
            float alpha = 0;
            for (int i = 0; i < Samples * Samples; i++)
            {
                var at = new Vector2(x + (i % Samples + 0.5f) / Samples, y + (i / Samples + 0.5f) / Samples) - _centre;
                var (sampleRgb, sampleAlpha) = ColorAt(at, shadowRadius);
                rgb += sampleRgb * sampleAlpha;
                alpha += sampleAlpha;
            }
            if (alpha > 0)
                rgb /= alpha;
            pixels[y * Width + x] = new Color((byte)rgb.X, (byte)rgb.Y, (byte)rgb.Z, (byte)(255 * alpha / (Samples * Samples)));
        }
        return pixels;
    }

    /// <summary>Colour and opacity (0 to 1) at a point relative to the drop's centre.</summary>
    private (Vector3 Rgb, float Alpha) ColorAt(Vector2 at, float shadowRadius)
    {
        var body = FromEnemy ? Red : Blue;
        if (Vector2.Distance(at, new Vector2(-Radius * 0.3f)) < Radius * 0.35f)
            return (Vector3.Lerp(body, new Vector3(255), 0.6f), 1);
        float fromCentre = at.Length() / Radius;
        if (fromCentre < 1)
            return (body * (fromCentre > 0.8f ? 0.75f : 1f), 1); // darker rim
        if (Vector2.Distance(at, new Vector2(0, Radius + 6)) < shadowRadius)
            return (Vector3.Zero, 0.2f);
        return (Vector3.Zero, 0);
    }

    private Texture2D Upload()
    {
        var image = Raylib.GenImageColor(Width, Height, Color.Blank);
        for (int i = 0; i < _pixels.Length; i++)
            Raylib.ImageDrawPixel(ref image, i % Width, i / Width, _pixels[i]);
        var texture = Raylib.LoadTextureFromImage(image);
        Raylib.UnloadImage(image);
        return texture;
    }
}
