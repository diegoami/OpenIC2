using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

public sealed partial class Game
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
    public void InitialiseNewGame(short screenHeight, short clientOriginY)
    {
        m.JointAlliance = null;
        m.SetU8(GameSaved, 0);
        m.SetU8(InBattle, 0);
        m.SetU8(BattleFlag, 0);
        m.SetI16(Season, 0);
        m.SetI16(Week, 1);
        m.SetI16(Year, 270);
        m.SetI16(PendingOffer, -1);
        m.SetI16(LastInfoLine, -1);
        m.SetI16(LastNews, 26);
        RefreshMercenaries();
        MoveStorms();

        for (int i = 0; i < NationCount; i++)
        {
            int n = Nation.At(i);
            int leader = Random(LeaderNamesPerNation);
            CopyString(LeaderName(i, leader), n + Nation.Leader);
            m.SetU8(n + 0x490, 0);
            m.SetU8(n + 0x46B, 1);
            m.SetU8(n + 0x46C, 1);
            m.SetI16(n + 0x486, 45);
            m.SetI16(n + 0x488, 55);
            m.SetI16(n + 0x48A, i);
            m.SetI16(n + 0x48C, 30);
            m.SetI16(n + 0x48E, 20);
            // Three window positions: left, top, height, width.
            SetWindow(n + 0x46E, 2, clientOriginY + 29, 170, 320);
            if (screenHeight < 600) SetWindow(n + 0x476, 332, clientOriginY + 29, 365, 303);
            else SetWindow(n + 0x476, 332, clientOriginY + 29, 461, 431);
            SetWindow(n + 0x47E, 2, clientOriginY + 224, screenHeight - 316, 320);
        }

        for (int i = 0; i < NationCount; i++) m.SetI16(SeatOrder + i * 2, i);
        for (int i = 0; i < NationCount; i++)
        {
            int a = SeatOrder + i * 2, b = SeatOrder + Random(NationCount) * 2;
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
    public void RefreshMercenaries()
    {
        for (int i = 0; i < MercenaryCount; i++)
        {
            int unit = Mercenaries + i * MercenaryBytes;
            // An empty slot gets a first chance to fill; every slot then has the ordinary chance.
            bool replace = m.I16(unit + 8) == -1 && Random(6) < 5;
            if (!replace && Random(9) <= 7) continue;

            int template = MercenaryTemplates + Random(MercenaryTemplateCount) * MercenaryBytes;
            m.Copy(template, unit, MercenaryBytes);
            int half = m.I16(template + 8) * 3 / 2;
            short troops = (short)(Random(half) + half);
            short largest = m.I16(UnitType.At(m.I16(template + 6)) + UnitType.StandardSize);
            m.SetI16(unit + 8, Math.Min(troops, largest));
            short quality = (short)(m.I16(template + 10) + 1 - Random(2));
            m.SetI16(unit + 10, Math.Min((short)9, Math.Max((short)5, quality)));
        }
    }

    /// <summary>Clears last turn's storms and places new ones for the season, original 0x451304.</summary>
    public void MoveStorms()
    {
        for (int i = 0; i < m.I16(FleetCount); i++) m.SetI16(Fleet.At(i) + Fleet.Cell, 0);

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
            if (Random(oneIn) != 0) continue;
            for (int dx = -2 * radius; dx <= 2 * radius; dx++)
                for (int dy = -2 * radius; dy <= 2 * radius; dy++)
                {
                    bool core = Math.Abs(dx) <= radius && Math.Abs(dy) <= radius;
                    if (core || Random(2) == 0) PlaceStorm(i, dx, dy);
                }
        }
    }

    /// <summary>Puts one storm cell on open sea or on a fleet, unless land is next to it, original 0x4511BC.</summary>
    private void PlaceStorm(int centre, int dx, int dy)
    {
        int x = m.I16(StormCentres + centre * 4) + dx, y = m.I16(StormCentres + centre * 4 + 2) + dy;
        for (int i = -1; i <= 1; i++)
            for (int j = -1; j <= 1; j++)
            {
                (int cx, int cy) = Clamp(x + i, y + j);
                if (m.I16(Cell(cx, cy)) is >= 20 and <= 99) return;
            }

        short here = m.I16(Cell(x, y));
        if (here == 0) m.SetI16(Cell(x, y), 1);
        else if (here is >= 300 and <= 347) m.SetI16(Fleet.At(FindFleet(x, y)) + Fleet.Cell, 1);
    }

    private void SetWindow(int address, int left, int top, int height, int width)
    {
        m.SetI16(address, left);
        m.SetI16(address + 2, top);
        m.SetI16(address + 4, height);
        m.SetI16(address + 6, width);
    }

    /// <summary>Copies a zero-terminated string, terminator included, original 0x405B00.</summary>
    private void CopyString(int from, int to)
    {
        do m.SetU8(to++, m.U8(from)); while (m.U8(from++) != 0);
    }
}
