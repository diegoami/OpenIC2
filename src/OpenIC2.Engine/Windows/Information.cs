using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

/// <summary>
/// The texts of the information window. The original builds them in its state, and saves keep them. Drawing is left to the
/// caller: after each of these the window shows <see cref="InformationLines"/>. A '-' ends a line's first column.
/// </summary>
public sealed partial class Game
{
    private const int UnitTypeBytes = 0x28, GradeBytes = 0xB;

    /// <summary>What the information window shows, or the news.</summary>
    public IReadOnlyList<string> InformationLines => Lines(InfoLines, m.I16(LastInfoLine));

    public IReadOnlyList<string> NewsLines => Lines(News, m.I16(LastNews));

    private List<string> Lines(int first, int last) =>
        [.. Enumerable.Range(0, Math.Clamp(last + 1, 0, NewsCapacity)).Select(i => TextAt(first + i * NewsBytes))];

    private void SetLine(int line, params ReadOnlySpan<byte[]> parts)
    {
        int at = InfoLines + line * NewsBytes;
        foreach (byte[] part in parts)
        {
            part.CopyTo(m.At(at, part.Length));
            at += part.Length;
        }
        m.SetU8(at, 0);
    }

    private static byte[] Number(int value) => Text(value.ToString(System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>A number at the end of its field of 11 letters, original 0x448F9C.</summary>
    private static byte[] PaddedAmount(int value) => Text(System.Text.Encoding.ASCII.GetString(Amount(value)).PadRight(10));

    /// <summary>A nation's state and relations, original 0x43BA7C.</summary>
    public void ShowNation(int nation)
    {
        int n = Nation.At(nation);
        bool own = nation == m.I16(CurrentNation);
        SetLine(0, Text("Nation -"), NationName(nation));
        SetLine(1, Text("Leader -"), StringAt(n + Nation.Leader));
        SetLine(2, Text("Capital -"), CityName(m.I16(n + Nation.Capital)));
        SetLine(3, Text("Cities -"), Number(m.I16(n + Nation.Cities)));
        SetLine(4, Text("Population -"), PaddedAmount(m.I32(n + Nation.Wealth)));
        SetLine(5, Text("Unity -"), StringAt(MoraleNames + m.I16(n + Nation.Unity) / 100 * GradeBytes));
        SetLine(6, Text("Tax rate -"), Number(m.I16(n + Nation.Tax)), Text("%"));
        if (own)
        {
            SetLine(7, Text("Mobilized -"), Number(m.I16(n + Nation.Mobilization)), Text("%"));
            SetLine(8, Text("Treasury -"), Amount(m.I32(n + Nation.Treasury)), Text(" talents"));
        }
        else
        {
            SetLine(7, Text("  "));
            SetLine(8, Text("  "));
        }
        SetLine(9, Text(" "));
        SetLine(10, Text("      INTERNATIONAL RELATIONS"));
        for (int other = 0; other < NationCount; other++)
        {
            int line = 11 + other, o = Nation.At(other);
            short relation = m.I16(n + Nation.Relations + other * 2);
            if (m.I16(o + Nation.Unity) == 0)
                SetLine(line, Text("   ( "), NationName(other), Text(Spelled(" conquerred by ")), NationName(m.I16(o + Nation.Conqueror)), Text(" )"));
            else if (other == nation) SetLine(line, Text("  "));
            else SetLine(line, NationName(other), Text("  -"), relation > 0 ? StringAt(RelationNames + relation * 6) : []);
        }
        m.SetI16(LastInfoLine, 26);
    }

    /// <summary>The city on a square, original 0x43BE5C.</summary>
    public void ShowCity(int x, int y)
    {
        int c = FindCity(x, y), city = City.At(c);
        short owner = m.I16(city + City.Owner), fort = m.I16(city + City.Fort), population = m.I16(city + City.Population);
        bool own = owner == m.I16(CurrentNation);
        SetLine(0, IsCapital(c) ? [Text("City -"), CityName(c), Text("  (capital of "), NationName(owner), Text(")")] : [Text("City -"), CityName(c)]);
        SetLine(1, Text("Controlled by -"), NationName(owner));
        SetLine(2, Text("Allegiance to -"), NationName(m.I16(city + City.Allegiance)));
        SetLine(3, Text("Population -"), PaddedAmount(population * 1000), Text("("),
            Number(population * 100 / m.I16(city + City.MaxPopulation)), Text("%)"));
        SetLine(4, Text("Loyalty -"), StringAt(MoraleNames + m.I16(city + City.Loyalty) / 10 * GradeBytes));

        int recruits = 0;
        for (int i = 0; i < Nation.RecruitCount; i++)
        {
            int recruit = Nation.RecruitAt(owner, i);
            if (m.I16(recruit + Recruit.City) == c) recruits += m.I16(recruit + Recruit.Troops);
        }
        SetLine(5, Text("Fortification -"), Number(fort > 100 ? fort % 100 : fort), Text("%"),
            fort > 100 ? Text("  (under construction)") : [], recruits > 0 ? [.. Text("   ("), .. Amount(recruits), .. Text(")")] : []);

        ushort tribute = m.U16(city + City.Tribute);
        byte[] number = Number((short)CityTribute(c));
        if (own) SetLine(6, Text("Tribute -"), number, Text("  talents"));
        else
            SetLine(6, Text("Tribute -"), tribute switch
            {
                < 11 => Text("poor"),
                < 31 => Text("moderate"),
                < 101 => Text("rich"),
                < 10001 => Text("very rich"),
                _ => number,
            });
        if (own) SetLine(7, Text("Supply -"), Number(m.I16(city + City.Supplies)), Text("  tons"));
        else SetLine(7, Text(" "));
        m.SetI16(LastInfoLine, 7);
    }

    /// <summary>The army on a square, or aboard the fleet there, original 0x43C33C. Of others the player learns less.</summary>
    public void ShowArmy(int x, int y)
    {
        int a = FindArmy(x, y), army = Army.At(a), all = ArmyTroops(a);
        bool own = m.I16(army + Army.Owner) == m.I16(CurrentNation);
        short supplies = m.I16(army + Army.Supplies), ground = m.I16(army + Army.Cell);
        SetLine(0, Text("Army of "), NationName(m.I16(army + Army.Owner)));
        SetLine(1, Text("Moves -"), own ? Number(m.I16(army + Army.Moves)) : []);
        SetLine(2, Text("Supply -"), own ? [.. Number(supplies), .. Text(" tons  ("), .. Number(supplies * 10000 / all), .. Text("%)")] : []);
        SetLine(3, Text("Morale -"), own ? StringAt(MoraleNames + 4 * GradeBytes + (m.I16(army + Army.Morale) - 51) / 4 * GradeBytes) : []);
        SetLine(4, Text("Money -"), own ? [.. Number(m.I16(army + Army.Money)), .. Text(" talents")] : []);
        int line = 5;
        if (ground >= 0) SetLine(line++, Text("Terrain -"), StringAt(TerrainNames + ground * 14));
        SetLine(line, Text("  "));

        int regulars = 0, mercenaries = 0;
        var troops = new int[5];
        for (int u = 0; u < Army.UnitCount; u++)
        {
            int unit = Army.UnitAt(a, u);
            short type = m.I16(unit + Unit.Type), men = m.I16(unit + Unit.Troops);
            troops[type] += men;
            short pay = (short)(men / 200 * m.I16(UnitType.At(type) + UnitType.Price));
            if (m.I16(unit + Unit.Label) == 0) regulars += pay;
            else mercenaries += pay * m.I16(unit + Unit.Quality) / 5;
        }
        for (int type = 0; type < 5; type++)
            SetLine(line + 1 + type, StringAt(UnitTypes + type * UnitTypeBytes), Text("-"), PaddedAmount(troops[type]));
        SetLine(line + 6, Text("Total troops -"), PaddedAmount(all));
        m.SetI16(LastInfoLine, line + 6);
        if (!own) return;
        SetLine(line + 7, Text("No. of units-"), Number(ArmyUnits(a)));
        SetLine(line + 8, Text("  "));
        SetLine(line + 9, Text("Regulars cost-"), Number(regulars), Text("  talents per quarter"));
        SetLine(line + 10, Text("Mercenary pay-"), Number(mercenaries), Text("  talents per quarter"));
        m.SetI16(LastInfoLine, line + 10);
    }

    /// <summary>The fleet on a square and the army aboard, original 0x43C890.</summary>
    public void ShowFleet(int x, int y)
    {
        int f = FindFleet(x, y), fleet = Fleet.At(f);
        bool own = m.I16(fleet + Fleet.Owner) == m.I16(CurrentNation);
        short ships = m.I16(fleet + Fleet.Ships), supplies = m.I16(fleet + Fleet.Supplies);
        if (m.I16(fleet + Fleet.Army) < 0) m.SetI16(LastInfoLine, 7);
        else
        {
            ShowArmy(x, y);
            short last = (short)(m.I16(LastInfoLine) + 8);
            for (int line = last; line > 9; line--) m.Copy(InfoLines + (line - 8) * NewsBytes, InfoLines + line * NewsBytes, NewsBytes);
            SetLine(8, Text("  "));
            SetLine(9, Text("Army"));
            m.SetI16(LastInfoLine, last);
        }
        SetLine(0, Text("Fleet of "), NationName(m.I16(fleet + Fleet.Owner)));
        SetLine(1, Text("Moves -"), own ? Number(m.I16(fleet + Fleet.Moves)) : []);
        SetLine(2, Text("Ships -"), Number(ships));
        SetLine(3, Text("Repair -"), own ? [.. Number(m.I16(fleet + Fleet.Condition)), .. Text("%")] : []);
        SetLine(4, Text("Supply -"), own ? [.. Number(supplies), .. Text(" tons  ("), .. Number(supplies * 100 / (ships * 8)), .. Text("%)")] : []);
        SetLine(5, Text("Money -"), own ? [.. Number(m.I16(fleet + Fleet.Money)), .. Text(" talents")] : []);
        SetLine(6, Text("Capacity -"), Amount(ships * 500), Text(" troops"));
        SetLine(7, Text("Sea-"), Text(m.I16(fleet + Fleet.Cell) == 0 ? "calm" : "rough"));
    }

    /// <summary>Mercenaries for hire at the city on a square, original 0x43CC40.</summary>
    public void ShowMercenaries(int x, int y)
    {
        short last = 0;
        for (int i = 0; i < MercenaryCount; i++)
        {
            int unit = Mercenaries + i * MercenaryBytes;
            if (m.I16(unit + 8) < 0 || m.I16(unit) != x || m.I16(unit + 2) != y) continue;
            // Between the names stand the spaces of the field the number was written into.
            byte[] troops = [.. Text("   "), .. Amount(m.I16(unit + 8))];
            SetLine(++last, StringAt(MercenaryNames + m.I16(unit + 4) * 20), Text("    "), StringAt(UnitTypes + m.I16(unit + 6) * UnitTypeBytes),
                [.. troops, .. Enumerable.Repeat((byte)' ', Math.Max(0, 13 - troops.Length))], StringAt(Grades + m.I16(unit + 10) * GradeBytes));
        }
        m.SetI16(LastInfoLine, last);
        SetLine(0, Text(last > 0 ? "Mercenaries at " : "There are no mercenaries at "), CityName(FindCity(x, y)));
    }

    /// <summary>The units of the player's own army on a square, original 0x43CDD8. For another's nothing changes.</summary>
    public void ShowArmyUnits(int x, int y)
    {
        int a = FindArmy(x, y);
        if (m.I16(Army.At(a) + Army.Owner) != m.I16(CurrentNation)) return;
        SetLine(0, Text("Army of "), NationName(m.I16(CurrentNation)));
        int u = 0;
        for (; u < Army.UnitCount && m.I16(Army.UnitAt(a, u) + Unit.Troops) > 0; u++)
        {
            int unit = Army.UnitAt(a, u);
            SetLine(u + 1, StringAt(unit + Unit.Name), Text("   "), StringAt(UnitTypes + m.I16(unit + Unit.Type) * UnitTypeBytes),
                Text("   "), Amount(m.I16(unit + Unit.Troops)), Text("   "), StringAt(Grades + m.I16(unit + Unit.Quality) * GradeBytes));
        }
        m.SetI16(LastInfoLine, u);
    }

    /// <summary>The units aboard the fleet on a square, original 0x43CF0C.</summary>
    public void ShowFleetUnits(int x, int y)
    {
        if (m.I16(Fleet.At(FindFleet(x, y)) + Fleet.Army) >= 0) ShowArmyUnits(x, y);
    }
}
