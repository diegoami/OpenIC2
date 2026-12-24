using System.Buffers.Binary;
using System.Text;

namespace OpenIC2.Original;

/// <summary>A piece of a help text in one style: letters, or a picture. A piece with a target leads to another topic, or shows it in a small window.</summary>
public sealed record HelpRun(string Text, bool Bold, double Size, uint Colour, HelpTopic? Target = null, bool Popup = false, Picture? Picture = null);

/// <summary>A paragraph, with its first tab stop in points.</summary>
public sealed record HelpParagraph(IReadOnlyList<HelpRun> Runs, bool Centred, double Indent);

public sealed class HelpTopic(string title)
{
    public string Title { get; } = title;
    public List<HelpParagraph> Paragraphs { get; } = [];
}

/// <summary>
/// Reads a help file of Windows 95, "WinHelp 4", as far as the original's needs it: texts, styles, jumps and pictures, both kinds of compression. The layout
/// follows public descriptions of the format. Tables are read as ordinary paragraphs.
/// </summary>
public sealed class HelpFile
{
    private const int BlockHeader = 12, LinkHeader = 21, BlockBytes = 4096, PositionsPerBlock = 0x4000, OffsetsPerBlock = 0x8000;
    private const byte TopicHeader = 2, Display = 0x20, Table = 0x23;
    private readonly byte[] file;
    private readonly Dictionary<string, byte[]> parts = [];
    private readonly Dictionary<uint, uint> contexts = [];
    private readonly Dictionary<int, uint> numbers = [];
    private readonly SortedList<uint, HelpTopic> topics = [];
    private readonly List<(bool Bold, double Size, uint Colour)> fonts = [];
    private readonly List<byte[]> phrases = [];
    private readonly Dictionary<int, Picture?> pictures = [];
    private readonly bool compressed;

    /// <exception cref="InvalidDataException">The file is damaged, or of a kind that is not supported.</exception>
    public HelpFile(byte[] content)
    {
        file = content;
        try
        {
            if (I32(file, 0) != 0x35F3F) throw new InvalidDataException("This is not a help file.");
            foreach (var (name, at) in Tree(Part(I32(file, 4)), text: true)) parts[name] = Part(at);
            byte[] system = Need("|SYSTEM");
            if (U16(system, 0) != 0x36C || U16(system, 2) < 21) throw new InvalidDataException("This kind of help file is not supported.");
            compressed = U16(system, 10) == 4;
            foreach (var (name, at) in Tree(Need("|CONTEXT"), text: false)) contexts[uint.Parse(name)] = (uint)at;
            byte[] map = parts.GetValueOrDefault("|CTXOMAP") ?? [0, 0];
            for (int i = 0; i < U16(map, 0); i++) numbers[I32(map, 2 + i * 8)] = (uint)I32(map, 6 + i * 8);
            ReadFonts();
            ReadPhrases();
            ReadTopics();
        }
        catch (Exception e) when (e is ArgumentOutOfRangeException or IndexOutOfRangeException or OverflowException or FormatException or ArgumentException)
        {
            throw new InvalidDataException("The help file is damaged.", e);
        }
    }

    public IReadOnlyList<HelpTopic> Topics => [.. topics.Values];

    /// <summary>The topic for a window's number, or null.</summary>
    public HelpTopic? ForNumber(int number) => numbers.TryGetValue(number, out uint offset) ? At(offset) : null;

    /// <summary>The topic that contains a place in the text.</summary>
    private HelpTopic? At(uint offset)
    {
        HelpTopic? last = null;
        foreach (var (start, topic) in topics)
        {
            if (start > offset) break;
            last = topic;
        }
        return last;
    }

    private byte[] Need(string name) => parts.TryGetValue(name, out byte[]? part) ? part : throw new InvalidDataException($"The help file has no part {name}.");

    private byte[] Part(int at) => file.AsSpan(at + 9, I32(file, at + 4)).ToArray();

    /// <summary>The entries of a tree of names or numbers.</summary>
    private static IEnumerable<(string Key, int Value)> Tree(byte[] tree, bool text)
    {
        int page = U16(tree, 4), node = U16(tree, 26), levels = U16(tree, 32);
        const int pages = 38;
        if (U16(tree, 0) != 0x293B) throw new InvalidDataException("The help file's index is damaged.");
        for (; levels > 1; levels--) node = U16(tree, pages + node * page + 4);
        for (int left = U16(tree, 30); node != 0xFFFF && left-- > 0; node = U16(tree, pages + node * page + 6))
        {
            int at = pages + node * page + 8;
            for (int i = U16(tree, pages + node * page + 2); i > 0; i--)
            {
                string key = text ? Letters(tree, at) : ((uint)I32(tree, at)).ToString();
                at += text ? key.Length + 1 : 4;
                yield return (key, I32(tree, at));
                at += 4;
            }
        }
    }

    private void ReadFonts()
    {
        byte[] font = Need("|FONT");
        for (int i = 0, at = U16(font, 6); i < U16(font, 2); i++, at += 11)
            fonts.Add(((font[at] & 1) != 0, font[at + 1] / 2.0, (uint)(font[at + 5] << 16 | font[at + 6] << 8 | font[at + 7])));
    }

    /// <summary>Common pieces of text, of which the topics only give the numbers. Their lengths are packed bit by bit.</summary>
    private void ReadPhrases()
    {
        if (!parts.TryGetValue("|PhrIndex", out byte[]? index)) return;
        int count = I32(index, 4), size = I32(index, 12), packed = I32(index, 16), bits = U16(index, 24) & 15;
        byte[] image = Need("|PhrImage");
        if (size != packed) image = Unpack(image);
        int word = 0, mask = 0, at = 28, from = 0;
        bool Bit()
        {
            mask <<= 1;
            if (mask == 0)
            {
                word = I32(index, at);
                at += 4;
                mask = 1;
            }
            return (word & mask) != 0;
        }
        for (int i = 0; i < count; i++)
        {
            int length = 1;
            while (Bit()) length += 1 << bits;
            for (int b = 0; b < bits; b++) if (Bit()) length += 1 << b;
            phrases.Add(image.AsSpan(from, length).ToArray());
            from += length;
        }
    }

    private static byte[] Unpack(ReadOnlySpan<byte> packed)
    {
        var plain = new List<byte>();
        for (int at = 0; at < packed.Length;)
        {
            int flags = packed[at++];
            for (int i = 0; i < 8 && at < packed.Length; i++, flags >>= 1)
            {
                if ((flags & 1) == 0)
                {
                    plain.Add(packed[at++]);
                    continue;
                }
                if (at + 1 >= packed.Length) return [.. plain];
                int code = packed[at] | packed[at + 1] << 8;
                at += 2;
                for (int n = 0, from = plain.Count - (code & 0xFFF) - 1; n < (code >> 12) + 3; n++) plain.Add(plain[from + n]);
            }
        }
        return [.. plain];
    }

    /// <summary>Text with numbers of phrases in between.</summary>
    private byte[] Expand(ReadOnlySpan<byte> data)
    {
        var plain = new List<byte>();
        for (int at = 0; at < data.Length;)
        {
            int code = data[at++];
            if ((code & 1) == 0) plain.AddRange(phrases[code / 2]);
            else if ((code & 3) == 1) plain.AddRange(phrases[code / 4 * 256 + 128 + data[at++]]);
            else if ((code & 7) == 3)
            {
                plain.AddRange(data.Slice(at, code / 8 + 1));
                at += code / 8 + 1;
            }
            else plain.AddRange(Enumerable.Repeat((byte)((code & 15) == 7 ? ' ' : 0), code / 16 + 1));
        }
        return [.. plain];
    }

    /// <summary>All blocks of the topics, each at a multiple of 16384 after room for its header, and how far each is filled.</summary>
    private (byte[] All, int[] Ends) Blocks()
    {
        byte[] topic = Need("|TOPIC");
        int count = (topic.Length + BlockBytes - 1) / BlockBytes;
        var all = new byte[count * PositionsPerBlock + PositionsPerBlock];
        var ends = new int[count + 1];
        for (int b = 0; b < count; b++)
        {
            ReadOnlySpan<byte> block = topic.AsSpan(b * BlockBytes, Math.Min(BlockBytes, topic.Length - b * BlockBytes));
            if (block.Length <= BlockHeader) break;
            byte[] plain = compressed ? Unpack(block[BlockHeader..]) : block[BlockHeader..].ToArray();
            int length = Math.Min(plain.Length, PositionsPerBlock - BlockHeader);
            plain.AsSpan(0, length).CopyTo(all.AsSpan(b * PositionsPerBlock + BlockHeader));
            ends[b] = b * PositionsPerBlock + BlockHeader + length;
        }
        return (all, ends);
    }

    private void ReadTopics()
    {
        var (all, ends) = Blocks();
        var records = new List<(HelpTopic Topic, bool Table, byte[] Format, byte[] Text)>();
        HelpTopic? topic = null;
        int block = 0, letters = 0;
        // Records can go on in the next block, past that block's header.
        byte[] Take(ref int at, int length)
        {
            var bytes = new byte[length];
            for (int i = 0; i < length; i++, at++)
            {
                if (at >= ends[at / PositionsPerBlock]) at = (at / PositionsPerBlock + 1) * PositionsPerBlock + BlockHeader;
                bytes[i] = all[at];
            }
            return bytes;
        }
        for (int at = BlockHeader; at >= 0;)
        {
            int start = at;
            byte[] header = Take(ref at, LinkHeader);
            int size = I32(header, 0), length = I32(header, 4), next = I32(header, 12), first = I32(header, 16);
            byte kind = header[20];
            byte[] format = Take(ref at, first - LinkHeader), text = Take(ref at, size - first);
            if (length > text.Length) text = Expand(text);
            if (start / PositionsPerBlock != block) (block, letters) = (start / PositionsPerBlock, 0);
            if (kind == TopicHeader) topics[(uint)(block * OffsetsPerBlock + letters)] = topic = new HelpTopic(Letters([.. text, 0], 0));
            else if (kind is Display or Table && topic is not null)
            {
                records.Add((topic, kind == Table, format, text));
                int f = 0;
                Long(format, ref f);
                letters += Word(format, ref f);
            }
            if (next <= start) break;
            at = next;
        }
        foreach (var r in records) ReadText(r.Topic, r.Table, r.Format, r.Text);
    }

    private static int Word(byte[] b, ref int at)
    {
        if ((b[at] & 1) != 0) return (U16(b, (at += 2) - 2)) >> 1;
        return b[at++] >> 1;
    }

    private static int Long(byte[] b, ref int at)
    {
        if ((b[at] & 1) != 0) return (int)((uint)I32(b, (at += 4) - 4) >> 1) - 0x40000000;
        return (U16(b, (at += 2) - 2) >> 1) - 0x4000;
    }

    private static int Short(byte[] b, ref int at)
    {
        if ((b[at] & 1) != 0) return (U16(b, (at += 2) - 2) >> 1) - 0x4000;
        return (b[at++] >> 1) - 0x40;
    }

    /// <summary>A record: texts ended by zeros, and for each one a command that says what comes next.</summary>
    private void ReadText(HelpTopic topic, bool table, byte[] f, byte[] text)
    {
        int at = 0, from = 0, columns = 1;
        Long(f, ref at);
        Word(f, ref at);
        if (table)
        {
            columns = f[at];
            at += 2 + (f[at + 1] is 0 or 2 ? 2 : 0) + columns * 4;
        }
        var runs = new List<HelpRun>();
        var (bold, size, colour) = fonts.Count > 0 ? fonts[0] : (false, 10, 0u);
        for (int column = 0; column < columns; column++)
        {
            if (table)
            {
                if (U16(f, at) == 0xFFFF) break;
                at += 5;
            }
            at += 4;
            int flags = U16(f, at);
            at += 2;
            double indent = 0;
            if ((flags & 1) != 0) Long(f, ref at);
            if ((flags & 2) != 0) Short(f, ref at);
            if ((flags & 4) != 0) Short(f, ref at);
            if ((flags & 8) != 0) Short(f, ref at);
            if ((flags & 16) != 0) indent = Short(f, ref at) / 2.0;
            if ((flags & 32) != 0) Short(f, ref at);
            if ((flags & 64) != 0) Short(f, ref at);
            if ((flags & 0x100) != 0) at += 3;
            if ((flags & 0x200) != 0)
                for (int tabs = Short(f, ref at); tabs > 0; tabs--)
                    if ((Word(f, ref at) & 0x4000) != 0) Word(f, ref at);
            bool centred = (flags & 0x800) != 0;
            HelpTopic? target = null;
            bool popup = false;
            while (from < text.Length || at < f.Length)
            {
                string piece = from < text.Length ? Letters(text, from) : "";
                from += piece.Length + 1;
                if (piece.Length > 0) runs.Add(new HelpRun(piece, bold, size, colour, target, popup));
                if (at >= f.Length) break;
                byte command = f[at++];
                if (command == 0xFF) break;
                switch (command)
                {
                    case 0x20: at += 4; break;
                    case 0x21: at += 2; break;
                    case 0x80:
                        (bold, size, colour) = fonts[Math.Min(fonts.Count - 1, U16(f, at))];
                        at += 2;
                        break;
                    case 0x81: runs.Add(new HelpRun("\n", bold, size, colour)); break;
                    case 0x82: End(); break;
                    case 0x83: runs.Add(new HelpRun("\t", bold, size, colour)); break;
                    case 0x86 or 0x87 or 0x88:
                        byte kind = f[at++];
                        int length = Long(f, ref at);
                        if (kind == 0x22) Word(f, ref at);
                        if (kind is 0x22 or 0x03 && U16(f, at) == 0 && PictureNumber(U16(f, at + 2)) is { } picture)
                            runs.Add(new HelpRun("", bold, size, colour, target, popup, picture));
                        at += length;
                        break;
                    case 0x89: target = null; break;
                    case 0x8B: runs.Add(new HelpRun("\u00A0", bold, size, colour, target, popup)); break;
                    case 0x8C: runs.Add(new HelpRun("-", bold, size, colour, target, popup)); break;
                    case 0xC8 or 0xCC: at += U16(f, at) + 2; break;
                    case 0xE0 or 0xE1:
                        (target, popup) = (At((uint)I32(f, at)), command == 0xE0);
                        at += 4;
                        break;
                    case 0xE2 or 0xE3 or 0xE6 or 0xE7:
                        (target, popup) = (contexts.TryGetValue((uint)I32(f, at), out uint offset) ? At(offset) : null, command is 0xE2 or 0xE6);
                        at += 4;
                        break;
                    case 0xEA or 0xEB or 0xEE or 0xEF: at += U16(f, at) + 2; break;
                    default: throw new InvalidDataException($"The help file has an unknown command {command:X2}.");
                }
            }
            if (runs.Count > 0) End();
            void End()
            {
                topic.Paragraphs.Add(new HelpParagraph([.. runs], centred, indent));
                runs.Clear();
            }
        }
    }

    /// <summary>A picture kept in the file, or null for a kind that is not supported.</summary>
    private Picture? PictureNumber(int number)
    {
        if (pictures.TryGetValue(number, out Picture? known)) return known;
        try
        {
            return pictures[number] = parts.TryGetValue($"|bm{number}", out byte[]? data) ? ReadPicture(data) : null;
        }
        catch (Exception e) when (e is InvalidDataException or ArgumentException or IndexOutOfRangeException)
        {
            return pictures[number] = null;
        }
    }

    private static Picture ReadPicture(byte[] b)
    {
        int at = I32(b, 4);                         // the first of perhaps several sizes
        int start = at;
        byte kind = b[at++], packing = b[at++];
        if (kind is not (5 or 6)) throw new InvalidDataException("Not a bitmap.");
        int Big(byte[] d, ref int p) => (d[p] & 1) != 0 ? (int)((uint)I32(d, (p += 4) - 4) >> 1) : U16(d, (p += 2) - 2) >> 1;
        Big(b, ref at);
        Big(b, ref at);
        Word(b, ref at);
        int bits = Word(b, ref at), width = Big(b, ref at), height = Big(b, ref at), colours = Big(b, ref at);
        Big(b, ref at);
        int packed = Big(b, ref at);
        Big(b, ref at);
        int data = I32(b, at);
        at += 8;
        if (width is < 1 or > 4096 || height is < 1 or > 4096 || bits is not (1 or 4 or 8)) throw new InvalidDataException("Not supported.");
        if (colours == 0) colours = 1 << bits;
        var palette = new uint[1 << bits];
        if (kind == 6) for (int i = 0; i < Math.Min(colours, palette.Length); i++) palette[i] = 0xFF000000 | (uint)I32(b, at + i * 4) & 0xFFFFFF;
        else (palette[0], palette[1]) = (0xFF000000, 0xFFFFFFFF);
        byte[] rows = b.AsSpan(start + data, Math.Min(packed, b.Length - start - data)).ToArray();
        if ((packing & 2) != 0) rows = Unpack(rows);
        if ((packing & 1) != 0) rows = Repeat(rows);
        int row = kind == 6 ? (width * bits + 31) / 32 * 4 : (width * bits + 15) / 16 * 2;
        var points = new uint[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                points[y * width + x] = palette[rows[(kind == 6 ? height - 1 - y : y) * row + x * bits / 8] >> (8 - bits - x * bits % 8) & (1 << bits) - 1];
        return new Picture(width, height, points);
    }

    /// <summary>Runs of equal bytes, or of different ones if the count's highest bit is set.</summary>
    private static byte[] Repeat(byte[] packed)
    {
        var plain = new List<byte>();
        for (int at = 0; at < packed.Length;)
        {
            int count = packed[at] & 0x7F;
            if ((packed[at++] & 0x80) != 0)
            {
                plain.AddRange(packed.AsSpan(at, count));
                at += count;
            }
            else plain.AddRange(Enumerable.Repeat(packed[at++], count));
        }
        return [.. plain];
    }

    private static string Letters(byte[] b, int at)
    {
        int end = Array.IndexOf(b, (byte)0, at);
        return Western(b.AsSpan(at, (end < 0 ? b.Length : end) - at));
    }

    /// <summary>Windows' western letters; .NET only knows the part it shares with Latin-1 without help.</summary>
    private static string Western(ReadOnlySpan<byte> bytes) => Encoding.Latin1.GetString(bytes)
        .Replace('\u0091', '‘').Replace('\u0092', '’').Replace('\u0093', '“').Replace('\u0094', '”').Replace('\u0096', '–').Replace('\u0097', '—').Replace('\u0095', '•');

    private static int I32(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));
    private static int U16(byte[] b, int at) => BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(at));
}
