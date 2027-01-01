using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

public sealed partial class Game
{
    /// <summary>Whether an army at war with the city's owner stands next to it, original 0x4497CC.</summary>
    private bool IsBesieged(int c)
    {
        int city = City.At(c);
        bool besieged = false;
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                int x = m.I16(city + City.X) + dx, y = m.I16(city + City.Y) + dy;
                if (m.I16(Cell(x, y)) is < 200 or > 247) continue;
                short owner = m.I16(Army.At(Math.Max(0, FindArmy(x, y))) + Army.Owner);
                if (m.I16(Nation.At(owner) + Nation.Relations + m.I16(city + City.Owner) * 2) == Relation.War) besieged = true;
            }
        return besieged;
    }

    /// <summary>The last city of a nation found next to a cell, or -1, original 0x4494E4.</summary>
    private int CityOfNationNextTo(int nation, int x, int y)
    {
        int found = -1;
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                (int cx, int cy) = Clamp(x + dx, y + dy);
                if (m.I16(Cell(cx, cy)) is >= 20 and <= 99 and var code && (code - 20) % 16 == nation) found = FindCity(cx, cy);
            }
        return found;
    }

    /// <summary>The city at a cell, or -1, original 0x4498D8.</summary>
    private int FindCity(int x, int y)
    {
        for (int c = 0; c < City.Count; c++)
            if (m.I16(City.At(c) + City.X) == x && m.I16(City.At(c) + City.Y) == y) return c;
        return -1;
    }

    /// <summary>Original 0x44B8D0.</summary>
    private bool IsCapital(int c)
    {
        for (int n = 0; n < NationCount; n++) if (m.I16(Nation.At(n) + Nation.Capital) == c) return true;
        return false;
    }

    /// <summary>A city's tribute at its present population, original 0x4498B0.</summary>
    private int CityTribute(int c)
    {
        int city = City.At(c);
        return m.I16(city + City.Tribute) * m.I16(city + City.Population) / m.I16(city + City.MaxPopulation);
    }

    /// <summary>Distance in king's moves, original 0x449018. Both arguments are addresses of coordinate pairs.</summary>
    private short Distance(int from, int to) => Math.Max(
        (short)Math.Abs(m.I16(from) - m.I16(to)), (short)Math.Abs(m.I16(from + 2) - m.I16(to + 2)));

    /// <summary>An unhappy city looks for a new master, original 0x44C204.</summary>
    private void Rebel(int c)
    {
        int city = City.At(c);
        short owner = m.I16(city + City.Owner), allegiance = m.I16(city + City.Allegiance);
        if (owner != allegiance)
        {
            // The original takes a nation without unity for a fallen one, even if it has cities, and then forgets those.
            if (m.I16(Nation.At(allegiance) + Nation.Unity) > 0 || (Fixed(Fixes.Revival) && HasCities(allegiance))) ChangeAllegiance(c, allegiance);
            else ReviveNation(allegiance);
            return;
        }

        // First the owner of an enemy army nearby, the last one found.
        int master = -1;
        for (int a = 0; a < m.I16(ArmyCount); a++)
        {
            short enemy = m.I16(Army.At(a) + Army.Owner);
            if (enemy > -1 && Distance(Army.At(a), city + City.X) < 10
                && m.I16(Nation.At(owner) + Nation.Relations + enemy * 2) == Relation.War) master = enemy;
        }
        // Otherwise a neighbouring nation, large and with its capital close.
        if (master == -1)
        {
            short best = -1000;
            for (int n = 0; n < NationCount; n++)
            {
                int nation = Nation.At(n);
                if ((uint)owner > 15 || (m.U16(nation + Nation.Neighbours) >> owner & 1) == 0 || m.I16(nation + Nation.Unity) <= 0) continue;
                int capital = City.At(m.I16(nation + Nation.Capital));
                short appeal = (short)(m.I16(nation + Nation.Cities) - 2 * Distance(city + City.X, capital + City.X));
                if (appeal > best) (master, best) = (n, appeal);
            }
        }
        if (master > -1) ChangeAllegiance(c, master);
    }

    /// <summary>For the fix only. The count in a nation's record is not enough: a conquered nation's is never cleared.</summary>
    private bool HasCities(int nation)
    {
        for (int c = 0; c < City.Count; c++) if (m.I16(City.At(c) + City.Owner) == nation) return true;
        return false;
    }

    /// <summary>A city goes over to another nation, original 0x44BED8.</summary>
    private void ChangeAllegiance(int c, int to, bool duringCapture = false)
    {
        MoveCityBetweenLists(c, to);
        int city = City.At(c), from = m.I16(city + City.Owner);
        int winner = Nation.At(to), loser = Nation.At(from);
        m.SetI16(city + City.Owner, to);

        m.SetI16(winner + Nation.Unity, Math.Min((short)990, (short)(m.I16(winner + Nation.Unity) + 3)));
        Add32(winner + Nation.Wealth, m.I16(city + City.Population) * 3000);
        Add16(winner + Nation.Cities, 1);
        Add32(winner + Nation.Treasury, (short)CityTribute(c) * 6);
        Add16(winner + Nation.TaxBase, CityTribute(c) * 4);

        m.SetI16(loser + Nation.Unity, Math.Max((short)250, (short)(m.I16(loser + Nation.Unity) - 20)));
        Add32(loser + Nation.Wealth, m.I16(city + City.Population) * -3000);
        Add16(loser + Nation.Cities, -1);
        Add16(loser + Nation.TaxBase, CityTribute(c) * -4);
        RemoveRecruitsOf(from, c);

        short loyalty = m.I16(city + City.Loyalty);
        m.SetI16(city + City.Loyalty, m.I16(city + City.Allegiance) == to
            ? Math.Min((short)90, (short)(140 - loyalty))
            : Math.Min((short)65, Math.Max((short)50, (short)(100 - loyalty))));
        DrawCity(c);
        AddNews(CityName(c), Text(" defects from "), NationName(from), Text(" to "), NationName(to), Text("."));

        if (m.I16(loser + Nation.Cities) == 0)
        {
            // A capture already announces the conquest after processing nearby defections.
            if (!duringCapture && Fixed(Fixes.ConquestNews)) AnnounceConqueredNation(from, to);
            EndNation(from, to);
        }
        if (m.U8(winner + Nation.Human) != 0) events.RefreshWindows();
    }

    /// <summary>The part of 0x44BED8 that removes a nation without cities.</summary>
    private void EndNation(int nation, int conqueror)
    {
        int n = Nation.At(nation);
        events.NationDisabled(nation);
        m.SetI16(n + Nation.Unity, 0);
        m.SetI16(n + Nation.Conqueror, conqueror);
        if (m.U8(n + Nation.Human) != 0) DeposeLeader(nation);
        for (int other = 0; other < NationCount; other++) SetRelation(nation, other, Relation.Peace);
        RemoveUnitsOf(nation, conqueror);
    }

    /// <summary>The part shared by 0x44BED8 and 0x44C528: armies and fleets vanish, fleets being built change owner.</summary>
    private void RemoveUnitsOf(int nation, int heir)
    {
        for (int a = 0, count = m.I16(ArmyCount); a < count; a++)
            if (m.I16(Army.At(a) + Army.Owner) == nation) RemoveArmy(a);
        for (int f = 0, count = m.I16(FleetCount); f < count; f++)
        {
            int fleet = Fleet.At(f);
            if (m.I16(fleet + Fleet.Owner) != nation) continue;
            if (m.I16(fleet + Fleet.Countdown) == -1) RemoveFleet(f);
            else m.SetI16(fleet + Fleet.Owner, heir);
        }
    }

    /// <summary>
    /// Brings back a fallen nation if more than seven of its former cities are unhappy enough, original 0x44C360.
    /// </summary>
    private void ReviveNation(int nation)
    {
        bool Rises(int c) => m.I16(City.At(c) + City.Allegiance) == nation && m.I16(City.At(c) + City.Loyalty) < 40;
        int rising = 0;
        for (int c = 0; c < City.Count; c++) if (Rises(c)) rising++;
        if (rising <= 7) return;

        int n = Nation.At(nation);
        m.SetI16(n + Nation.Unity, 450);
        m.SetI16(n + Nation.Conqueror, -1);
        m.SetI32(n + Nation.Treasury, 0);
        m.SetI16(n + Nation.TaxBase, 0);
        m.SetI16(n + Nation.Cities, 0);
        m.SetI16(n + Nation.Tax, 20);
        m.SetI16(n + Nation.Mobilization, 50);
        for (int i = 0; i < Nation.RecruitCount; i++) m.SetI16(Nation.RecruitAt(nation, i) + Recruit.Troops, 0);
        for (int other = 0; other < NationCount; other++) m.SetI16(n + Nation.Relations + other * 2, Relation.Peace);
        CopyString(LeaderName(nation, Random(LeaderNamesPerNation)), n + Nation.Leader);

        for (int c = 0; c < City.Count; c++)
        {
            if (!Rises(c)) continue;
            SetRelation(nation, m.I16(City.At(c) + City.Owner), -8);
            ChangeAllegiance(c, nation);
        }

        int capital = -1, best = 0;
        for (int c = 0; c < City.Count; c++)
            if (m.I16(City.At(c) + City.Owner) == nation && CityStrength(c) is var strength && strength > best) (capital, best) = (c, strength);
        // The original would go on with a number left over from earlier work.
        if (capital < 0) throw new InvalidDataException("A revived nation has no city fit to be its capital.");
        MakeCapital(nation, capital);
        events.NationEnabled(nation);
    }

    /// <summary>The part shared by 0x44C360 and 0x44BD2C: a new capital grows and gets the capital's sign.</summary>
    private void MakeCapital(int nation, int c)
    {
        m.SetI16(Nation.At(nation) + Nation.Capital, c);
        int city = City.At(c);
        m.SetI16(city + City.Loyalty, Math.Min((short)99, (short)(m.I16(city + City.Loyalty) + 8)));
        m.SetI16(city + City.Fort, Math.Min((short)99, (short)(m.I16(city + City.Fort) + 10)));
        Add16(city + City.Population, 10);
        Add16(city + City.MaxPopulation, 20);
        Add16(city + City.Tribute, 25);
        m.SetI16(Cell(m.I16(city + City.X), m.I16(city + City.Y)), nation + 84);
    }

    /// <summary>A city's defensive strength, original 0x44A98C.</summary>
    private int CityStrength(int c)
    {
        int city = City.At(c);
        short fort = m.I16(city + City.Fort), loyalty = m.I16(city + City.Loyalty), owner = m.I16(city + City.Owner);
        int strength = loyalty * 150 + (fort > 100 ? fort % 100 : fort) * 250 + m.I16(city + City.Population) * 200;
        if (IsCapital(c) && loyalty > 59) strength = strength * 5 / 3;
        if (owner != m.I16(city + City.Allegiance)) strength = strength * 4 / 5;
        for (int i = 0; i < Nation.RecruitCount; i++)
        {
            int recruit = Nation.RecruitAt(owner, i);
            if (m.I16(recruit + Recruit.City) == c) strength += m.I16(recruit + Recruit.Troops) / 2;
        }
        return strength;
    }

    /// <summary>Moves a city from its owner's list to another nation's, kept in name order, original 0x44B8F4.</summary>
    private void MoveCityBetweenLists(int c, int to)
    {
        int from = Nation.At(m.I16(City.At(c) + City.Owner));
        int ListEntry(int nation, int i) => nation + Nation.CityList + i * 2;

        short count = m.I16(from + Nation.Cities);
        int position = -1;
        for (int i = 0; i < count; i++) if (m.I16(ListEntry(from, i)) == c) position = i;
        // The original would use a number left over from its caller.
        if (position < 0) throw new InvalidDataException("A city is missing from its owner's list.");
        for (int i = position; i < count; i++) m.SetI16(ListEntry(from, i), m.I16(ListEntry(from, i + 1)));
        m.SetI16(ListEntry(from, count - 1), -1);

        int target = Nation.At(to);
        count = m.I16(target + Nation.Cities);
        position = count;
        for (int i = 0; i < count && position == count; i++)
            if (CompareStrings(City.At(c), City.At(m.I16(ListEntry(target, i)))) < 0) position = i;
        for (int i = count; i > position; i--) m.SetI16(ListEntry(target, i), m.I16(ListEntry(target, i - 1)));
        m.SetI16(ListEntry(target, position), c);
    }

    /// <summary>Puts a city's sign for its size and owner on the map, original 0x44A794. Capitals keep theirs.</summary>
    private void DrawCity(int c)
    {
        if (IsCapital(c)) return;
        int city = City.At(c);
        int size = m.U16(city + City.Population) switch { < 25 => 20, < 50 => 36, < 100 => 52, _ => 68 };
        m.SetI16(Cell(m.I16(city + City.X), m.I16(city + City.Y)), m.I16(city + City.Owner) + size);
    }

    /// <summary>Original 0x405C08.</summary>
    private int CompareStrings(int a, int b)
    {
        while (m.U8(a) == m.U8(b) && m.U8(b) != 0) (a, b) = (a + 1, b + 1);
        return m.U8(a) - m.U8(b);
    }
}
