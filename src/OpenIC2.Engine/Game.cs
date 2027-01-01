using System.Text;
using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

/// <summary>
/// The ported rules, working on one game state. The class is split by subject over several files.
/// Arithmetic follows the original: words wrap at 16 bits where its instructions use words.
/// </summary>
public sealed partial class Game(GameMemory memory, IGameEvents gameEvents)
{
    private readonly GameMemory m = memory;
    private readonly IGameEvents events = gameEvents;

    /// <summary>For trying something out: decides instead of the game's random numbers, which then stay as they are.</summary>
    public Func<int, int>? Chance { get; init; }

    private int Random(int limit) => Chance is null ? DelphiRandom.Next(m, limit) : Chance(limit);

    private static int Cell(int x, int y) => Map + x * MapColumnBytes + y * 2;

    /// <summary>The map cell, or the nearest one inside the map.</summary>
    private static (int X, int Y) Clamp(int x, int y) => (Math.Clamp(x, 0, MapWidth - 1), Math.Clamp(y, 0, MapHeight - 1));

    private void Add16(int address, int amount) => m.SetI16(address, m.I16(address) + amount);

    private void Add32(int address, int amount) => m.SetI32(address, m.I32(address) + amount);

    /// <summary>Adds a line to the news, dropping the oldest when full, original 0x449240.</summary>
    private void AddNews(params ReadOnlySpan<byte[]> parts)
    {
        if (m.I16(LastNews) == NewsCapacity - 1) m.Copy(News + NewsBytes, News, NewsBytes * (NewsCapacity - 1));
        m.SetI16(LastNews, Math.Min(NewsCapacity - 1, m.I16(LastNews) + 1));
        int at = News + m.I16(LastNews) * NewsBytes;
        foreach (byte[] part in parts)
        {
            part.CopyTo(m.At(at, part.Length));
            at += part.Length;
        }
        m.SetU8(at, 0);
        events.NewsChanged();
    }

    private static byte[] Text(string text) => Encoding.ASCII.GetBytes(text);

    /// <summary>A number with thousands separators, as the original writes sums of money: original 0x448F3C with
    /// its helpers, original 0x448E74 and original 0x448F18.</summary>
    private static byte[] Amount(int value)
    {
        string digits = Math.Abs((long)value).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
        return Text(value < 0 ? "- " + digits : digits);
    }

    /// <summary>The bytes of a zero-terminated string in the state.</summary>
    private byte[] StringAt(int address)
    {
        int end = address;
        while (m.U8(end) != 0) end++;
        return m.At(address, end - address).ToArray();
    }

    private byte[] NationName(int nation) => StringAt(Nation.At(nation) + Nation.Name);

    private byte[] CityName(int city) => StringAt(City.At(city));
}
