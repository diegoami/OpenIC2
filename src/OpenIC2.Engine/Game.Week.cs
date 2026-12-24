using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

public sealed partial class Game
{
    private const int Winter = 3;

    /// <summary>
    /// Moves the world on by two weeks once every nation has had its turn, original 0x4514EC.
    /// </summary>
    public void AdvanceCalendar()
    {
        for (int c = 0; c < City.Count; c++) SupplyCity(c);
        for (int a = 0; a < m.I16(ArmyCount); a++) SupplyArmy(a);
        for (int f = 0; f < m.I16(FleetCount); f++) if (m.I16(Fleet.At(f) + Fleet.Owner) > -1) SupplyFleet(f);
        MoveStorms();

        for (int n = 0; n < NationCount; n++)
            for (int i = 0; i < Nation.RecruitCount; i++)
            {
                int state = Nation.RecruitAt(n, i) + Recruit.State;
                if (m.I16(state) > -1) m.SetI16(state, Math.Min((short)24, (short)(m.I16(state) + 2)));
            }

        m.SetI16(Week, (m.I16(Week) + 2) % 12);
        if (m.I16(Week) == 1)
        {
            EndSeason();
            RefreshMercenaries();
            m.SetI16(Season, (m.I16(Season) + 1) % 4);
            if (m.I16(Season) == 0) Add16(Year, -1);
        }

        AddNews(Text(" "));
        AddNews(Text($"Week  {m.I16(Week)}      "), StringAt(SeasonName(m.I16(Season))), Text($"      {m.I16(Year)}BC"));
    }

    private static int SeasonName(int season) => Seasons + season * 10;

    /// <summary>How well the land feeds people and armies this season.</summary>
    private int Forage => m.I16(SeasonName(m.I16(Season)) + 8);

    /// <summary>Food and building work in one city.</summary>
    private void SupplyCity(int c)
    {
        int city = City.At(c);
        short population = m.I16(city + City.Population);
        short harvest = (short)(population * (Forage - 40) / 10);
        harvest -= (short)(harvest * m.I16(Nation.At(m.I16(city + City.Owner)) + Nation.Mobilization) / 200);
        if (IsBesieged(c)) harvest = Math.Min(harvest, (short)0);
        Add16(city + City.Supplies, harvest);
        m.SetI16(city + City.Supplies, Math.Max((short)0, Math.Min(m.I16(city + City.Supplies), (short)(population * 10))));
        if (m.I16(city + City.Supplies) == 0 && m.I16(Season) == Winter && Random(3) == 0) Add16(city + City.Loyalty, -1);

        int fort = city + City.Fort;
        if (m.I16(fort) <= 100) return;
        if (IsBesieged(c))
        {
            m.SetI16(fort, m.I16(fort) % 100);     // the work is lost
            return;
        }
        Add16(fort, Math.Min(10, m.I16(fort) / 100));
        Add16(fort, -Math.Min((short)1000, (short)(m.I16(fort) / 100 * 100)));
    }

    /// <summary>Movement, food and morale of one army.</summary>
    private void SupplyArmy(int a)
    {
        int army = Army.At(a), troops = ArmyTroops(a);
        m.SetI16(army + Army.Moves, 10 - Math.Min((short)5, (short)(troops / 20000)));
        bool aboard = m.I16(army + Army.Cell) == -1;
        Add16(army + Army.Supplies, aboard ? -(troops / 200) : -((90 - Forage) * troops / 20000));
        m.SetI16(army + Army.Supplies, Math.Max((short)0, m.I16(army + Army.Supplies)));

        short fed = (short)(m.I16(army + Army.Supplies) * 10000 / troops);
        if (fed < 10)
        {
            m.SetI16(army + Army.Morale, Math.Max((short)51, (short)(m.I16(army + Army.Morale) - 2)));
            Add16(army + Army.Moves, -1);
        }
        if (fed > 15 && m.I16(army + Army.Morale) < 70) Add16(army + Army.Morale, 1);
    }

    /// <summary>Building, wear, weather and movement of one fleet.</summary>
    private void SupplyFleet(int f)
    {
        int fleet = Fleet.At(f);
        m.SetI16(fleet + Fleet.RouteX, -1);
        m.SetI16(fleet + Fleet.Supplies, Math.Max((short)0, (short)(m.I16(fleet + Fleet.Supplies) - m.I16(fleet + Fleet.Ships))));
        if (m.I16(fleet + Fleet.Countdown) > 0) Add16(fleet + Fleet.Countdown, -2);
        if (m.I16(fleet + Fleet.Countdown) == 0)
        {
            LaunchFleet(f);
            return;
        }
        if (m.I16(fleet + Fleet.Countdown) != -1) return;

        short wear = Math.Max((short)1, (short)(Random(100 - m.I16(fleet + Fleet.Condition)) / 10));
        if (m.I16(Season) == Winter) wear = Math.Min((short)5, (short)(wear * 2));
        if (m.I16(fleet + Fleet.Cell) == 1) wear = Math.Min((short)8, (short)(wear * 3));
        if (CityOfNationNextTo(m.I16(fleet + Fleet.Owner), m.I16(fleet + Fleet.X), m.I16(fleet + Fleet.Y)) > -1) wear /= 2;
        else
        {
            wear += (short)(wear + 1);
            if (m.I16(Season) == Winter && Random(20) == 0) wear = 30;
        }

        if (wear > 5) DamageFleet(f, 100, wear + 100);
        else Add16(fleet + Fleet.Condition, -wear);

        if (m.I16(fleet + Fleet.Condition) < 40)
        {
            events.PlaySound(8);
            AddNews(Text("A fleet belonging to "), NationName(m.I16(fleet + Fleet.Owner)), Text(" is lost at sea."));
            RemoveFleet(f);
        }
        else if (wear > 5)
            AddNews(Text("A fleet belonging to "), NationName(m.I16(fleet + Fleet.Owner)), Text(" is damaged in a storm."));

        // The original goes on to work out the moves of a fleet that has just been lost.
        short ships = m.I16(fleet + Fleet.Ships);
        m.SetI16(fleet + Fleet.Moves, 30 - (ships - 50) / 10);
        if (m.I16(fleet + Fleet.Army) > -1)
            Add16(fleet + Fleet.Moves, -(ArmyTroops(m.I16(fleet + Fleet.Army)) / 100 / ships + 1));
        if (m.I16(fleet + Fleet.Supplies) == 0)
        {
            Add16(fleet + Fleet.Moves, -3);
            Add16(fleet + Fleet.Condition, -Random(2));
        }
        if (m.I16(fleet + Fleet.Condition) < 70) Add16(fleet + Fleet.Moves, -((70 - m.I16(fleet + Fleet.Condition)) / 4));
    }
}
