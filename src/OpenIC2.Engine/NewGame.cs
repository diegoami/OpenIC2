using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

/// <summary>Setting up a new game after the data file is loaded.</summary>
public static class NewGame
{
    // Three colours per nation, as Windows colour values.
    private static readonly uint[] Colours =
    [
        0x800080, 0xFFFFFF, 0xFF0000,  0x0000FF, 0x000000, 0xFFFFFF,  0x008080, 0xFFFFFF, 0x000080,
        0x800000, 0xFFFFFF, 0xFF00FF,  0xFFFFFF, 0xFF0000, 0x808080,  0x00FF00, 0x000000, 0x808080,
        0x000080, 0xFFFF00, 0x808080,  0xFFFF00, 0x000000, 0xFF00FF,  0x00FFFF, 0x000000, 0x0000FF,
        0x800000, 0x008080, 0xFFFF00,  0x008000, 0x000000, 0x00FFFF,  0x808000, 0x000000, 0xFF0000,
        0xFF0000, 0x000000, 0xFFFF00,  0xFF00FF, 0x000000, 0x0000FF,  0x0000FF, 0xC0C0C0, 0x800080,
        0x808080, 0xFFFFFF, 0x000000,
    ];

    /// <summary>
    /// Original 0x448AA4. The original first seeds the generator from the clock; here the caller sets
    /// <see cref="RandomSeed"/> beforehand.
    /// </summary>
    /// <param name="screenHeight">Screen height in pixels; it sets the default window positions.</param>
    /// <param name="clientOriginY">Screen y of the top of the main window's client area.</param>
    public static void Initialise(GameMemory m, short screenHeight, short clientOriginY)
    {
        m.SetU8(GameSaved, 0);
        m.SetU8(InBattle, 0);
        m.SetU8(BattleFlag, 0);
        m.SetI16(Season, 0);
        m.SetI16(Week, 1);
        m.SetI16(Year, 270);
        m.SetI16(PendingOffer, -1);
        m.SetI16(SelectedNews, -1);
        m.SetI16(LastNews, 26);
        RefreshMercenaries(m);
        MoveStorms(m);

        for (int i = 0; i < NationCount; i++)
        {
            int n = Nations + i * NationBytes;
            int leader = DelphiRandom.Next(m, LeaderNamesPerNation);
            CopyString(m, LeaderNames + (i * LeaderNamesPerNation + leader) * LeaderNameBytes, n + 0xB);
            m.SetU8(n + 0x490, 0);
            m.SetU8(n + 0x46B, 1);
            m.SetU8(n + 0x46C, 1);
            m.SetI16(n + 0x486, 45);
            m.SetI16(n + 0x488, 55);
            m.SetI16(n + 0x48A, i);
            m.SetI16(n + 0x48C, 30);
            m.SetI16(n + 0x48E, 20);
            // Three window positions: left, top, height, width.
            SetWindow(m, n + 0x46E, 2, clientOriginY + 29, 170, 320);
            if (screenHeight < 600) SetWindow(m, n + 0x476, 332, clientOriginY + 29, 365, 303);
            else SetWindow(m, n + 0x476, 332, clientOriginY + 29, 461, 431);
            SetWindow(m, n + 0x47E, 2, clientOriginY + 224, screenHeight - 316, 320);
        }

        for (int i = 0; i < NationCount; i++) m.SetI16(SeatOrder + i * 2, i);
        for (int i = 0; i < NationCount; i++)
        {
            int a = SeatOrder + i * 2, b = SeatOrder + DelphiRandom.Next(m, NationCount) * 2;
            (short x, short y) = (m.I16(a), m.I16(b));
            m.SetI16(a, y);
            m.SetI16(b, x);
        }
        m.SetI16(CurrentSeat, 0);
        m.SetI16(CurrentNation, m.I16(SeatOrder));

        for (int i = 0; i < Colours.Length; i++)
            m.SetU32(Nations + i / 3 * NationBytes + 0x424 + i % 3 * 4, Colours[i]);
    }

    /// <summary>Replaces some of the mercenary units on offer, original 0x449130.</summary>
    public static void RefreshMercenaries(GameMemory m)
    {
        for (int i = 0; i < MercenaryCount; i++)
        {
            int unit = Mercenaries + i * MercenaryBytes;
            // An empty slot gets a first chance to fill; every slot then has the ordinary chance.
            bool replace = m.I16(unit + 8) == -1 && DelphiRandom.Next(m, 6) < 5;
            if (!replace && DelphiRandom.Next(m, 9) <= 7) continue;

            int template = MercenaryTemplates + DelphiRandom.Next(m, MercenaryTemplateCount) * MercenaryBytes;
            m.Copy(template, unit, MercenaryBytes);
            int half = m.I16(template + 8) * 3 / 2;
            short troops = (short)(DelphiRandom.Next(m, half) + half);
            short largest = m.I16(UnitTypes + 0x1A + m.I16(template + 6) * 0x28);
            m.SetI16(unit + 8, Math.Min(troops, largest));
            short quality = (short)(m.I16(template + 10) + 1 - DelphiRandom.Next(m, 2));
            m.SetI16(unit + 10, Math.Min((short)9, Math.Max((short)5, quality)));
        }
    }

    /// <summary>Clears last turn's storms and places new ones for the season, original 0x451304.</summary>
    public static void MoveStorms(GameMemory m)
    {
        for (int i = 0; i < m.I16(FleetCount); i++) m.SetI16(Fleets + i * FleetBytes + FleetInStorm, 0);

        for (int i = 0; i < StormCentreCount; i++)
        {
            int cx = m.I16(StormCentres + i * 4), cy = m.I16(StormCentres + i * 4 + 2);
            for (int x = cx - 10; x <= cx + 10; x++)
                for (int y = cy - 10; y <= cy + 10; y++)
                    if (m.I16(Cell(x, y)) == 1) m.SetI16(Cell(x, y), 0);
        }

        short week = m.I16(Week);
        (int oneIn, int radius) = m.I16(Season) switch
        {
            0 => week <= 5 ? (15, 4) : (30, 3),
            1 => (40, 2),
            2 => week < 7 ? (30, 3) : (15, 4),
            3 => (5, 5),
            var s => throw new InvalidDataException($"Season {s} does not exist."),
        };
        for (int i = 0; i < StormCentreCount; i++)
        {
            if (DelphiRandom.Next(m, oneIn) != 0) continue;
            for (int dx = -2 * radius; dx <= 2 * radius; dx++)
                for (int dy = -2 * radius; dy <= 2 * radius; dy++)
                {
                    bool core = Math.Abs(dx) <= radius && Math.Abs(dy) <= radius;
                    if (core || DelphiRandom.Next(m, 2) == 0) PlaceStorm(m, i, dx, dy);
                }
        }
    }

    /// <summary>Puts one storm cell on open sea or on a fleet, unless land is next to it, original 0x4511BC.</summary>
    private static void PlaceStorm(GameMemory m, int centre, int dx, int dy)
    {
        int x = m.I16(StormCentres + centre * 4) + dx, y = m.I16(StormCentres + centre * 4 + 2) + dy;
        for (int i = -1; i <= 1; i++)
            for (int j = -1; j <= 1; j++)
            {
                short near = m.I16(Cell(Math.Clamp(x + i, 0, MapWidth - 1), Math.Clamp(y + j, 0, MapHeight - 1)));
                if (near is >= 20 and <= 99) return;
            }

        short here = m.I16(Cell(x, y));
        if (here == 0) m.SetI16(Cell(x, y), 1);
        else if (here is >= 300 and <= 347) m.SetI16(Fleets + FindFleet(m, x, y) * FleetBytes + FleetInStorm, 1);
    }

    /// <summary>The first fleet standing on a cell, or -1, original 0x449970.</summary>
    public static int FindFleet(GameMemory m, int x, int y)
    {
        for (int i = 0; i < m.I16(FleetCount); i++)
        {
            int fleet = Fleets + i * FleetBytes;
            if (m.I16(fleet) == x && m.I16(fleet + 2) == y && m.I16(fleet + FleetCoveredCell) > -1) return i;
        }
        return -1;
    }

    private static int Cell(int x, int y) => Map + x * MapColumnBytes + y * 2;

    private static void SetWindow(GameMemory m, int address, int left, int top, int height, int width)
    {
        m.SetI16(address, left);
        m.SetI16(address + 2, top);
        m.SetI16(address + 4, height);
        m.SetI16(address + 6, width);
    }

    /// <summary>Copies a zero-terminated string, terminator included, original 0x405B00.</summary>
    private static void CopyString(GameMemory m, int from, int to)
    {
        do m.SetU8(to++, m.U8(from)); while (m.U8(from++) != 0);
    }
}
