using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using OpenIC2.Original;

namespace OpenIC2.App;

/// <summary>How the points of a picture change those below, named after Windows' raster operations.</summary>
public enum Blend { Copy, And, MergePaint, Invert, Erase }

/// <summary>A picture to paint on, point by point as the original did.</summary>
public sealed class Surface(int width, int height)
{
    private const uint Opaque = 0xFF000000;
    public Picture Picture { get; } = new(width, height, new uint[width * height]);

    /// <summary>Paints a picture, stretched to a size. See-through points change nothing.</summary>
    public void Draw(Picture p, int left, int top, int w, int h, Blend blend = Blend.Copy, Func<uint, uint>? recolour = null)
    {
        for (int y = Math.Max(0, -top); y < h && top + y < height; y++)
            for (int x = Math.Max(0, -left); x < w && left + x < width; x++)
            {
                uint from = p[x * p.Width / w, y * p.Height / h];
                if (from >> 24 == 0) continue;
                if (recolour is not null) from = recolour(from);
                ref uint to = ref Picture.Points[(top + y) * width + left + x];
                to = Opaque | blend switch
                {
                    Blend.And => to & from,
                    Blend.MergePaint => to | ~from,
                    Blend.Invert => to ^ from,
                    Blend.Erase => from & ~to,
                    _ => from,
                };
            }
    }

    public void Draw(Picture p, int left, int top, Blend blend = Blend.Copy, Func<uint, uint>? recolour = null) =>
        Draw(p, left, top, p.Width, p.Height, blend, recolour);

    /// <summary>Fills a rectangle, as far as it is on the surface.</summary>
    public void Fill(int left, int top, int w, int h, uint colour)
    {
        for (int y = Math.Max(0, top); y < Math.Min(height, top + h); y++)
            for (int x = Math.Max(0, left); x < Math.Min(width, left + w); x++) Picture.Points[y * width + x] = colour;
    }

    public static Bitmap ToBitmap(Picture p)
    {
        GCHandle points = GCHandle.Alloc(p.Points, GCHandleType.Pinned);
        try
        {
            return new Bitmap(PixelFormat.Bgra8888, AlphaFormat.Unpremul, points.AddrOfPinnedObject(), new PixelSize(p.Width, p.Height),
                new Vector(96, 96), p.Width * 4);
        }
        finally
        {
            points.Free();
        }
    }
}
