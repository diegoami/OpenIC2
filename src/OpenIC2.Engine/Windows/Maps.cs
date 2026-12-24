using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

/// <summary>The original's sets of 32 by 32 pictures for the unit map.</summary>
public enum TileSet { Terrain, SmallTowns, Towns, LargeTowns, Cities, Capitals, Armies, Fleets }

/// <summary>A square of the unit map. Armies and fleets are painted in their nation's colours, otherwise the nation is -1.</summary>
public readonly record struct Tile(TileSet Set, int Picture, int Nation);

/// <summary>A sign on the area map: 0 a city, 1 a capital, 2 an army, 3 a fleet, from 4 on mercenaries by type. Black or white.</summary>
public readonly record struct MapMark(int X, int Y, int Picture, bool White);

public sealed partial class Game
{
    /// <summary>What the unit map shows on a square, original 0x445B38 and original 0x445D38. Nothing for an unknown code.</summary>
    public Tile? TileAt(int x, int y)
    {
        short code = m.I16(Cell(x, y));
        return code switch
        {
            >= 0 and < 12 => new Tile(TileSet.Terrain, code, -1),
            >= MapCode.FirstCity and <= MapCode.LastCity => new Tile(TileSet.SmallTowns + (code - MapCode.FirstCity) / 16, (code - MapCode.FirstCity) % 16, -1),
            >= MapCode.FirstArmy and <= MapCode.LastArmy => new Tile(TileSet.Armies, (code - MapCode.FirstArmy) / 16, (code - MapCode.FirstArmy) % 16),
            >= MapCode.FirstFleet and <= MapCode.LastFleet => new Tile(TileSet.Fleets, (code - MapCode.FirstFleet) / 16, (code - MapCode.FirstFleet) % 16),
            _ => null,
        };
    }

    /// <summary>
    /// Scrolls the unit map of the current nation, as far as the map goes. From original 0x445D38. The window's inside is given in
    /// points, scroll bars included.
    /// </summary>
    public void ScrollMap(int x, int y, int width, int height)
    {
        m.SetI16(CurrentNationRecord + Nation.MapX, Math.Max(0, Math.Min(x, MapWidth - 1 - Whole(width - 15))));
        m.SetI16(CurrentNationRecord + Nation.MapY, Math.Max(0, Math.Min(y, MapHeight - 1 - Whole(height - 45))));
    }

    /// <summary>
    /// A click on the area map centres the unit map there, original 0x43E63C and original 0x4462AC. Sizes are those of both
    /// windows' insides; the first 30 points of the area map's height are its buttons.
    /// </summary>
    public void CentreMap(int clickX, int clickY, int areaWidth, int areaHeight, int width, int height)
    {
        int x = Math.Max((short)0, (short)(clickX - (short)(width / 64))) * MapWidth / areaWidth;
        int y = Math.Max((short)0, (short)(clickY - (short)(height / 64) - 30)) * MapHeight / (areaHeight - 30);
        x = Math.Min((short)x, (short)(MapWidth - Whole(width - 15)));
        y = Math.Min((short)y, (short)(MapHeight - Whole(height - 45)));
        ScrollMap(x, y, width, height);
    }

    /// <summary>Squares that fit into so many points.</summary>
    private static short Whole(int points) => (short)(points / 32);

    internal bool IsShown(int nation) => m.I16(CurrentNationRecord + Nation.ShownNation) is var shown && (shown == nation || shown == NationCount);

    /// <summary>What the area map's button 0 to 10 marks, without colours. 10 is a single city.</summary>
    internal IEnumerable<(int X, int Y, int Picture)> Places(int kind, int city)
    {
        switch (kind)
        {
            case 0:                                     // original 0x43E210
                for (int c = 0; c < City.Count; c++)
                    if (IsShown(m.I16(City.At(c) + City.Owner))) yield return CityMark(c, 0);
                break;
            case 1:                                     // original 0x43E288
                for (int n = 0; n < NationCount; n++)
                    if (m.I16(Nation.At(n) + Nation.Unity) > 0 && IsShown(n)) yield return CityMark(m.I16(Nation.At(n) + Nation.Capital), 1);
                break;
            case 2:                                     // original 0x43E31C
                for (int a = 0; a < m.I16(ArmyCount); a++)
                    if (m.I16(Army.At(a) + Army.Owner) is >= 0 and var owner && IsShown(owner))
                        yield return (m.I16(Army.At(a) + Army.X), m.I16(Army.At(a) + Army.Y), 2);
                break;
            case 3:                                     // original 0x43E3AC
                for (int f = 0; f < m.I16(FleetCount); f++)
                    if (m.I16(Fleet.At(f) + Fleet.Countdown) == -1 && m.I16(Fleet.At(f) + Fleet.Owner) is >= 0 and var admiral && IsShown(admiral))
                        yield return (m.I16(Fleet.At(f) + Fleet.X), m.I16(Fleet.At(f) + Fleet.Y), 3);
                break;
            case >= 4 and <= 9:                         // original 0x43E470
                for (int i = 0; i < MercenaryCount; i++)
                {
                    int unit = Mercenaries + i * MercenaryBytes;
                    short type = m.I16(unit + 6);
                    if (m.I16(unit + 8) >= 0 && (type == kind - 4 || kind == 9)) yield return (m.I16(unit), m.I16(unit + 2), type + 4);
                }
                break;
            case 10:                                    // original 0x43E534
                yield return CityMark(city, IsCapital(city) ? 1 : 0);
                break;
        }
        (int, int, int) CityMark(int c, int picture) => (m.I16(City.At(c) + City.X), m.I16(City.At(c) + City.Y), picture);
    }

    internal short ShownNation
    {
        get => m.I16(CurrentNationRecord + Nation.ShownNation);
        set => m.SetI16(CurrentNationRecord + Nation.ShownNation, value);
    }

    /// <summary>Changes between the coloured and the plain area map. The marks go, see <see cref="AreaMap.Clear"/>. Original 0x43DFD4.</summary>
    public void ToggleAreaMap() =>
        m.SetU8(CurrentNationRecord + Nation.ColouredAreaMap, (byte)(m.U8(CurrentNationRecord + Nation.ColouredAreaMap) ^ 1));
}

/// <summary>
/// The marks on the area map. Each press of a button adds some, in black and white by turns, and the last 50 presses are
/// repeated when the window is painted again.
/// </summary>
public sealed class AreaMap(Game game)
{
    private const int Remembered = 50;
    private readonly List<(short Kind, short Subject)> drawn = [];
    private bool white;

    /// <summary>The presses remembered: what was shown, and for which nation or city.</summary>
    public IReadOnlyList<(short Kind, short Subject)> Drawn => drawn;

    public void Clear()
    {
        drawn.Clear();
        white = false;
    }

    /// <summary>Marks cities (0), capitals (1), armies (2), fleets (3), or mercenaries of a type (4 to 8) or all types (9).</summary>
    public List<MapMark> Show(int kind)
    {
        Remember((short)kind, game.ShownNation);       // original 0x43E594
        return Mark(kind, 0);
    }

    /// <summary>Everything a nation has, original 0x43E440.</summary>
    public List<MapMark> ShowAll() => [.. Show(0), .. Show(1), .. Show(3), .. Show(2)];

    public List<MapMark> ShowCity(int city)
    {
        Remember(10, (short)city);
        return Mark(10, city);
    }

    /// <summary>All marks once more, with the present state of the game, original 0x43DE0C.</summary>
    public List<MapMark> Repaint()
    {
        List<MapMark> marks = [];
        short shown = game.ShownNation;
        white = false;
        foreach (var (kind, subject) in drawn)
        {
            if (kind < 5) game.ShownNation = subject;
            marks.AddRange(Mark(kind, subject));
        }
        game.ShownNation = shown;
        return marks;
    }

    private List<MapMark> Mark(int kind, int city)
    {
        if (kind == 10) white = true;
        List<MapMark> marks = [.. game.Places(kind, city).Select(p => new MapMark(p.X, p.Y, p.Picture, white))];
        if (kind != 10) white = !white;
        return marks;
    }

    private void Remember(short kind, short subject)
    {
        if (drawn.Count == Remembered) drawn.RemoveAt(0);
        drawn.Add((kind, subject));
    }
}
