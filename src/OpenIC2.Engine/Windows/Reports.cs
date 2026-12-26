using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

public sealed partial class Game
{
    /// <summary>
    /// The balance sheet of the current nation, original 0x45376C: income from taxes, tribute, trade and in all; costs of government,
    /// fleets, recruits, regulars, mercenaries and in all; the treasury and how deep it may fall.
    /// </summary>
    public IReadOnlyList<string> BalanceSheet()
    {
        int n = CurrentNationRecord, current = m.I16(CurrentNation);
        int Price(int type) => m.I16(UnitType.At(type) + UnitType.Price);
        int taxes = m.I16(n + Nation.TaxBase) * m.I16(n + Nation.Tax) / 100, tribute = m.I16(n + Nation.TaxBase) >> 2, trade = TradeIncome(current);
        int government = m.I32(n + Nation.Wealth) / 20000 + m.I16(n + Nation.Cities) * 7, fleets = 0, recruits = 0, regulars = 0, mercenaries = 0;
        for (int f = 0; f < m.I16(FleetCount); f++)
            if (m.I16(Fleet.At(f) + Fleet.Owner) == current) fleets += m.I16(Fleet.At(f) + Fleet.Ships) * 3;
        for (int i = 0; i < Nation.RecruitCount; i++)
        {
            int recruit = Nation.RecruitAt(current, i);
            if (m.I16(recruit + Recruit.Troops) > 0) recruits += m.I16(recruit + Recruit.Troops) / 200 * Price(m.I16(recruit + Recruit.Type));
        }
        for (int a = 0; a < m.I16(ArmyCount); a++)
        {
            if (m.I16(Army.At(a) + Army.Owner) != current) continue;
            for (int u = 0; u < Army.UnitCount; u++)
            {
                int unit = Army.UnitAt(a, u);
                if (m.I16(unit + Unit.Troops) <= 0) continue;
                int pay = m.I16(unit + Unit.Troops) / 200 * Price(m.I16(unit + Unit.Type));
                if (m.I16(unit + Unit.Label) == 0) regulars += pay;
                else mercenaries += m.I16(unit + Unit.Quality) * pay / 5;
            }
        }
        int limit = Math.Min(20000, m.I32(n + Nation.Wealth) / 500);
        limit -= (uint)limit switch { <= 5000 => limit % 100, <= 10000 => limit % 500, <= 20000 => limit % 1000, _ => 0 };
        return [.. ((int[])[taxes, tribute, trade, taxes + tribute + trade, government, fleets, recruits, regulars, mercenaries,
            government + fleets + recruits + regulars + mercenaries, m.I32(n + Nation.Treasury), limit]).Select(Padded)];
    }

    /// <summary>
    /// What a player whose leader falls is told, original 0x455E38: two lines on how it ended, one on the years in power, and four lines each
    /// on the nation at the start and now.
    /// </summary>
    public IReadOnlyList<string> FallenLeaderReport()
    {
        int nation = m.I16(FallenLeader), n = Nation.At(nation), year = m.I16(Year);
        string name = TextAt(n);
        short conqueror = m.I16(n + Nation.Conqueror);
        string why = m.I16(n + Nation.Cities) > 333 ? "You have conquerred the Mediterranean, a unique achievement."
            : year == 250 ? "You have reached the end of your allotted 20 years."
            : conqueror >= 0 ? $"Your nation has been conquerred by {TextAt(Nation.At(conqueror))}."
            : m.I16(n + Nation.Unity) < 400 ? "Your unpopularity has forced the army to overthrow you."
            : "Your army have deposed you because they have not been paid.";
        return
        [
            $"The game is over for {TextAt(n + Nation.Leader)} the leader of {name}.", Spelled(why),
            $"Your {(year < 269 ? $"{270 - year} years " : " short time ")}in power in {name} produced these changes.",
            $"{name} in 270 BC.", "Population" + Padded(m.I32(n + 0x434)), $"Cities   {m.I16(n + 0x448)}", $"Treasury {Padded(m.I32(n + 0x43C))} talents",
            $"{name} in {year} BC.", "Population" + Padded(m.I32(n + Nation.Wealth)).PadRight(13), $"Cities   {m.I16(n + Nation.Cities)}",
            $"Treasury {Padded(m.I32(n + Nation.Treasury))} talents",
        ];
    }

    /// <summary>
    /// A nation's cities for the window that finds one, with a capital in capitals, original 0x43D7DC. The names leave out gaps in the
    /// nation's list, but the original takes the number of a line as a place in the list itself; with a gap it finds another city.
    /// </summary>
    public IReadOnlyList<(int City, string Name)> CitiesOf(int nation)
    {
        short Entry(int i) => m.I16(Nation.At(nation) + Nation.CityList + i * 2);
        return [.. Enumerable.Range(0, City.Count).Select(i => (int)Entry(i)).Where(c => c > -1)
            .Select((c, line) => ((int)Entry(line), IsCapital(c) ? RecruitsDialog.Capitals(TextAt(City.At(c))) : TextAt(City.At(c))))];
    }

    /// <summary>Shows a city on the unit map, original 0x43D93C: more or less in the middle.</summary>
    public void CentreOnCity(int city, int width, int height) => CentreOn(m.I16(City.At(city) + City.X), m.I16(City.At(city) + City.Y), width, height);

    /// <summary>The same for any square.</summary>
    public void CentreOn(int atX, int atY, int width, int height)
    {
        int x = Math.Max(0, atX - width / 64), y = Math.Max(0, atY - height / 64);
        ScrollMap(Math.Min(x, MapWidth - Whole(width - 15)), Math.Min(y, MapHeight - Whole(height - 45)), width, height);
    }
}
