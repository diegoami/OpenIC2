using System.Buffers.Binary;

namespace OpenIC2.Original;

/// <summary>A picture, one number 0xAARRGGBB for each point, row by row from the top.</summary>
public sealed record Picture(int Width, int Height, uint[] Points)
{
    private const int LargestSide = 4096;

    public uint this[int x, int y] => Points[y * Width + x];

    public Picture Part(int left, int top, int width, int height)
    {
        var points = new uint[width * height];
        for (int y = 0; y < height; y++) Array.Copy(Points, (top + y) * Width + left, points, y * width, width);
        return new Picture(width, height, points);
    }

    /// <summary>Reads an uncompressed Windows bitmap with a palette, the only kind in the original.</summary>
    /// <exception cref="InvalidDataException">It is another kind of picture, or damaged.</exception>
    public static Picture FromBitmap(ReadOnlySpan<byte> file)
    {
        if (file.Length < 54 || file[0] != 'B' || file[1] != 'M') throw new InvalidDataException("This is not a bitmap.");
        int start = Number(file, 10), header = Number(file, 14), width = Number(file, 18), height = Number(file, 22);
        int bits = BinaryPrimitives.ReadUInt16LittleEndian(file[28..]), colours = Number(file, 46);
        if (bits is not (1 or 4 or 8) || Number(file, 30) != 0 || header < 40 || width is < 1 or > LargestSide || height is < 1 or > LargestSide)
            throw new InvalidDataException("This kind of bitmap is not supported.");
        if (colours == 0) colours = 1 << bits;
        int row = (width * bits + 31) / 32 * 4;
        if (colours < 0 || colours > 1 << bits || header > file.Length || 14 + header + colours * 4 > file.Length || start < 0 || (long)start + row * height > file.Length)
            throw new InvalidDataException("The bitmap is damaged.");

        var palette = new uint[1 << bits];
        for (int i = 0; i < colours; i++) palette[i] = 0xFF000000 | (uint)Number(file, 14 + header + i * 4) & 0xFFFFFF;
        var points = new uint[width * height];
        for (int y = 0; y < height; y++)
        {
            var line = file.Slice(start + (height - 1 - y) * row, row);
            for (int x = 0; x < width; x++)
                points[y * width + x] = palette[line[x * bits / 8] >> (8 - bits - x * bits % 8) & (1 << bits) - 1];
        }
        return new Picture(width, height, points);
    }

    /// <summary>The picture on a button. The colour in its bottom left corner is see-through, as in Delphi.</summary>
    public static Picture FromGlyph(FormObject button)
    {
        if (button.Properties.GetValueOrDefault("Glyph.Data") is not byte[] { Length: > 4 } data)
            throw new InvalidDataException($"The button {button.Name} has no picture.");
        Picture p = FromBitmap(data.AsSpan(4));
        uint clear = p[0, p.Height - 1];
        return p with { Points = Array.ConvertAll(p.Points, point => point == clear ? 0 : point) };
    }

    /// <summary>The pictures of an image list, in order. Where its mask is set they are see-through.</summary>
    public static Picture[] FromImageList(FormObject list)
    {
        if (list.Properties.GetValueOrDefault("Bitmap") is not byte[] { Length: > 8 } data) return [];    // filled while the game runs
        int length = Number(data, 0), count = Number(data, 4);
        if (length < 0 || length > data.Length - 8) throw new InvalidDataException($"The image list {list.Name} is damaged.");
        Picture all = FromBitmap(data.AsSpan(8, length)), mask = FromBitmap(data.AsSpan(8 + length));
        int width = list.Number("Width", 16), height = list.Number("Height", 16);
        if (width < 1 || height < 1 || mask.Width != all.Width || mask.Height != all.Height || count < 0 || count > all.Width / width * (all.Height / height))
            throw new InvalidDataException($"The image list {list.Name} is damaged.");
        var points = new uint[all.Points.Length];
        for (int i = 0; i < points.Length; i++) points[i] = (mask.Points[i] & 0xFFFFFF) != 0 ? 0 : all.Points[i];
        Picture clear = all with { Points = points };
        int across = all.Width / width;
        return [.. Enumerable.Range(0, count).Select(i => clear.Part(i % across * width, i / across * height, width, height))];
    }

    private static int Number(ReadOnlySpan<byte> bytes, int at) => BinaryPrimitives.ReadInt32LittleEndian(bytes[at..]);
}
