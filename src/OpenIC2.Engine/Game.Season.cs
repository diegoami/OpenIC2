using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

public sealed partial class Game
{
    /// <summary>Upkeep, growth, taxes, unrest and cooling tempers at the end of a season, original 0x451B40.</summary>
    public void EndSeason()
    {
        for (int f = 0; f < m.I16(FleetCount); f++)
        {
            int fleet = Fleet.At(f);
            if (m.I16(fleet + Fleet.Owner) > -1 && m.I16(fleet + Fleet.Countdown) == -1)
                Add32(Nation.At(m.I16(fleet + Fleet.Owner)) + Nation.Treasury, -3 * m.I16(fleet + Fleet.Ships));
        }

        for (int a = 0; a < m.I16(ArmyCount); a++) if (m.I16(Army.At(a) + Army.Owner) > -1) PayArmy(a);

        for (int n = 0; n < NationCount; n++)
            for (int i = 0; i < Nation.RecruitCount; i++)
            {
                int recruit = Nation.RecruitAt(n, i);
                short troops = m.I16(recruit + Recruit.Troops);
                if (troops > 0)
                    Add32(Nation.At(n) + Nation.Treasury, -(troops / 200 * m.I16(UnitType.At(m.I16(recruit + Recruit.Type)) + UnitType.Price)));
            }

        for (int n = 0; n < NationCount; n++)
        {
            m.SetI32(Nation.At(n) + Nation.Wealth, 0);
            m.SetI16(Nation.At(n) + Nation.TaxBase, 0);
        }
        for (int c = 0; c < City.Count; c++) EndCitySeason(c);
        for (int n = 0; n < NationCount; n++) if (m.I16(Nation.At(n) + Nation.Unity) > 0) EndNationSeason(n);

        // Only the first eight columns: an original bug. Both sides of a pair within them cool twice.
        for (int n = 0; n < NationCount; n++)
            for (int other = Fixed(Fixes.Resentment) ? n + 1 : 0; other < (Fixed(Fixes.Resentment) ? NationCount : 8); other++)
            {
                short relation = m.I16(Nation.At(n) + Nation.Relations + other * 2);
                if (relation >= 0) continue;
                int next = relation + 1;
                if (Random(3) == 0) next = Math.Min(0, next + 2);
                SetRelation(n, other, (short)next);
            }
    }

    /// <summary>Regulars are paid by the treasury, mercenaries from the army's purse or they desert.</summary>
    private void PayArmy(int a)
    {
        int army = Army.At(a);
        for (int u = 0; u < Army.UnitCount; u++)
        {
            int unit = Army.UnitAt(a, u);
            short troops = m.I16(unit + Unit.Troops);
            if (troops <= 0) continue;
            short pay = (short)(troops / 200 * m.I16(UnitType.At(m.I16(unit + Unit.Type)) + UnitType.Price));
            if (m.I16(unit + Unit.Label) == 0) Add32(Nation.At(m.I16(army + Army.Owner)) + Nation.Treasury, -pay);
            else if (m.I16(army + Army.Money) > 0) Add16(army + Army.Money, -(pay * m.I16(unit + Unit.Quality) / 5));
            else
            {
                // The last unit moves into the deserters' slot, already passed, and so goes unpaid.
                Add16(army + Army.Supplies, -(troops / 100));
                RemoveUnit(a, u);
            }
        }
        m.SetI16(army + Army.Money, Math.Max((short)0, m.I16(army + Army.Money)));
        m.SetI16(army + Army.Supplies, Math.Max((short)0, m.I16(army + Army.Supplies)));
    }

    private void EndCitySeason(int c)
    {
        int city = City.At(c);
        int Owner() => Nation.At(m.I16(city + City.Owner));

        if (m.I16(city + City.Population) < m.I16(city + City.MaxPopulation) && !IsBesieged(c))
        {
            short growth = (short)((m.I16(city + City.MaxPopulation) - m.I16(city + City.Population)) / 4);
            growth -= (short)(growth * m.I16(Owner() + Nation.Tax) / 120);
            growth -= (short)(growth * m.I16(Owner() + Nation.Mobilization) / 300);
            Add16(city + City.Population, growth + 1);
            m.SetI16(city + City.Population, Math.Min(m.I16(city + City.Population), m.I16(city + City.MaxPopulation)));
        }
        Add32(Owner() + Nation.Wealth, m.I16(city + City.Population) * 3000);
        Add16(Owner() + Nation.TaxBase, CityTribute(c) * 4);

        if (m.I16(Owner() + Nation.Tax) < 11 && m.I16(city + City.Loyalty) < 80) Add16(city + City.Loyalty, Random(4));
        if (Random(3) == 0) Add16(city + City.Loyalty, -(Random(m.I16(Owner() + Nation.Tax)) / 8));
        if (m.I16(city + City.Loyalty) < 30 && !IsCapital(c)) Rebel(c);
    }

    private void EndNationSeason(int n)
    {
        int nation = Nation.At(n);
        m.SetI16(nation + Nation.Mobilization, Math.Max((short)0, (short)(m.I16(nation + Nation.Mobilization) - 3)));
        short taxBase = m.I16(nation + Nation.TaxBase), tax = m.I16(nation + Nation.Tax);
        Add32(nation + Nation.Treasury,
            taxBase * tax / 100 + taxBase / 4 - m.I16(nation + Nation.Cities) * 7 - m.I32(nation + Nation.Wealth) / 20000);
        Add32(nation + Nation.Treasury, TradeIncome(n));

        short unity = (short)(15 - m.I16(nation + Nation.Mobilization) / 5 + 10 - tax / 2 + m.I16(nation + Nation.Unity));
        m.SetI16(nation + Nation.Unity, Math.Min((short)990, Math.Max((short)300, unity)));

        if (m.U8(nation + Nation.Human) != 0 || Random(9) != 0) return;
        int treasury = m.I32(nation + Nation.Treasury);
        if (m.I16(nation + Nation.Unity) < 400 || m.I32(nation + Nation.Wealth) / -500 > treasury || treasury < -20000)
            DeposeLeader(n);
    }

    /// <summary>What trade partners and allies bring in, original 0x4499EC.</summary>
    private short TradeIncome(int n)
    {
        short income = 0;
        for (int other = 0; other < NationCount; other++)
            if (m.I16(Nation.At(n) + Nation.Relations + other * 2) is Relation.Trade or Relation.Alliance)
                income += (short)(m.I16(Nation.At(other) + Nation.TaxBase) / 12);
        return income;
    }
}
