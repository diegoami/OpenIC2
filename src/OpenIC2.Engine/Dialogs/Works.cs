using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

// Fortifying a city, repairing and building fleets, and taxes: dialogs around a single number.
public sealed partial class Game
{
    /// <summary>Original 0x448004.</summary>
    public FortifyDialog? Fortify(MapSelection s)
    {
        if (s.City < 0 || m.I16(City.At(s.City) + City.Owner) != m.I16(CurrentNation)) return null;
        short fort = m.I16(City.At(s.City) + City.Fort);
        if (IsBesieged(s.City)) events.Refuse("You cannot fortify a city which is under siege.");
        else if (fort == 100) events.Refuse("This city cannot be fortified any further.");
        else if (fort > 100) events.Refuse("This city is already being fortified.");
        else return new(this, s.City);
        return null;
    }

    /// <summary>Opened by original 0x4404C0; its figures are original 0x440658, Cancel is original 0x440838.</summary>
    public sealed class FortifyDialog(Game game, int city) : Dialog
    {
        private readonly GameMemory m = game.m;
        private short points;

        private int Record => City.At(city);

        private int Cost => m.I16(Record + City.Population) * points;

        public override IReadOnlyList<int> Numbers => [city, points];

        public override IReadOnlyList<string> Figures =>
            [$"{m.I16(Record + City.Fort)} %", $"{m.I16(Record + City.Fort) + points} %", $"{Cost}"];

        /// <summary>Original 0x44076C.</summary>
        public void Change(bool large, bool down)
        {
            points += (short)((large ? 10 : 1) * (down ? -1 : 1));
            points = Math.Max((short)0, Math.Min(points, (short)(100 - m.I16(Record + City.Fort))));
        }

        /// <summary>The work is paid at once and takes time, original 0x4407E4.</summary>
        public void Accept()
        {
            game.Add16(Record + City.Fort, points * 100);
            game.Add32(game.CurrentTreasury, -Cost);
            Closed = true;
        }
    }

    /// <summary>Original 0x4478C8.</summary>
    public RepairDialog? RepairFleet(MapSelection s)
    {
        if (!IsOwnFleet(s.Fleet)) return null;
        int fleet = Fleet.At(s.Fleet);
        if (CityOfNationNextTo(m.I16(CurrentNation), m.I16(fleet + Fleet.X), m.I16(fleet + Fleet.Y)) == -1)
            events.Refuse("The fleet can only be repaired at one of your cities.");
        else if (m.I16(fleet + Fleet.Army) >= 0) events.Refuse("A fleet cannot be repaired while it is carrying an army.");
        else return new(this, s.Fleet);
        return null;
    }

    /// <summary>Opened by original 0x440AC4; its figures are original 0x440C14, Cancel is original 0x440E04.</summary>
    public sealed class RepairDialog(Game game, int fleet) : Dialog
    {
        private readonly GameMemory m = game.m;
        private short points;

        private int Record => Fleet.At(fleet);

        private int Cost => m.I16(Record + Fleet.Ships) * points / 5;

        public override IReadOnlyList<int> Numbers => [fleet, points];

        public override IReadOnlyList<string> Figures =>
            [$"{m.I16(Record + Fleet.Condition)} %", $"{m.I16(Record + Fleet.Condition) + points} %", $"{Cost}"];

        /// <summary>Original 0x440D28.</summary>
        public void Change(bool large, bool down)
        {
            points += (short)((large ? 10 : 1) * (down ? -1 : 1));
            points = Math.Max((short)0, Math.Min(points, (short)(100 - m.I16(Record + Fleet.Condition))));
        }

        /// <summary>Original 0x440D9C.</summary>
        public void Accept()
        {
            if (points > 0)
            {
                game.Add16(Record + Fleet.Condition, points);
                m.SetI16(Record + Fleet.Moves, 0);
                game.Add32(Nation.At(m.I16(Record + Fleet.Owner)) + Nation.Treasury, -Cost);
            }
            Closed = true;
        }
    }

    /// <summary>The part of 0x45B2BC that opens the tax dialog.</summary>
    public TaxDialog ChangeTax() => new(this);

    /// <summary>Opened by original 0x453E6C; its figures are original 0x453FB8, Cancel is original 0x4540F4.</summary>
    public sealed class TaxDialog(Game game) : Dialog
    {
        private readonly GameMemory m = game.m;
        private short tax = game.m.I16(game.CurrentNationRecord + Nation.Tax);

        private string Income(int rate) => Money(m.I16(game.CurrentNationRecord + Nation.TaxBase) * rate / 100);

        public override IReadOnlyList<int> Numbers => [tax];

        public override IReadOnlyList<string> Figures
        {
            get
            {
                short before = m.I16(game.CurrentNationRecord + Nation.Tax);
                return [$"{before}", Income(before), $"{tax}", Income(tax)];
            }
        }

        /// <summary>The slider moves, original 0x45409C.</summary>
        public void Set(int rate) => tax = (short)rate;

        /// <summary>Original 0x4540B8.</summary>
        public void Accept()
        {
            m.SetI16(game.CurrentNationRecord + Nation.Tax, tax);
            game.events.RefreshWindows();
            Closed = true;
        }
    }

    /// <summary>Tells of the fleets being built and opens the dialog for another, original 0x45B3A8.</summary>
    public BuildFleetDialog? BuildNewFleet()
    {
        bool building = false;
        for (int f = 0; f < m.I16(FleetCount); f++)
        {
            int fleet = Fleet.At(f);
            if (m.I16(fleet + Fleet.Owner) != m.I16(CurrentNation) || m.I16(fleet + Fleet.Countdown) < 0) continue;
            events.Refuse($"A fleet of {m.I16(fleet + Fleet.Ships)} ships will be ready in {m.I16(fleet + Fleet.Countdown)} weeks at "
                + $"{TextAt(City.At(m.I16(fleet + Fleet.Condition)))}.");
            building = true;
        }
        int city = FindShipyard(m.I16(CurrentNation));
        if (city == -1)
            events.Refuse(building ? "You do not have a free coastal city at this time." : "Only nations with coastal cities can build fleets.");
        else if (m.I16(FleetCount) == 99) events.Refuse("You cannot build a fleet at this time.");
        else return new(this, city);
        return null;
    }

    /// <summary>Opened by original 0x45583C; its figures are original 0x4558E8, Cancel is original 0x455B90.</summary>
    public sealed class BuildFleetDialog(Game game, int city) : Dialog
    {
        private short ships;

        public override IReadOnlyList<int> Numbers => [ships, city];

        public override IReadOnlyList<string> Figures => [$"{ships}", Money(ships * 10), $"{ships * 3}", Money(ships * 500)];

        /// <summary>Original 0x455A30.</summary>
        public void Change(bool large, bool down)
        {
            ships += (short)((large ? 10 : 1) * (down ? -1 : 1));
            ships = Math.Max((short)10, Math.Min((short)100, ships));
        }

        /// <summary>Original 0x455A94.</summary>
        public void Accept()
        {
            if (ships > 0)
            {
                game.StartFleet(game.m.I16(CurrentNation), city, ships);
                game.events.Refuse($"The fleet will be built at {game.TextAt(City.At(city))}.");
                game.events.RefreshWindows();
            }
            Closed = true;
        }
    }

    /// <summary>
    /// The coastal city nearest to the capital that is free to build a fleet, or -1, original 0x4496E0. The original means
    /// to skip cities that already build one, but reads a launched fleet's condition as a city too.
    /// </summary>
    private int FindShipyard(int nation)
    {
        int found = -1;
        short nearest = 1000;
        for (int c = 0; c < City.Count; c++)
        {
            int city = City.At(c);
            short x = m.I16(city + City.X), y = m.I16(city + City.Y);
            if (m.I16(city + City.Owner) != nation || IsClosedSea(x, y) || FreeCellNextTo(x, y, land: false).X < 0) continue;
            short distance = Distance(city + City.X, City.At(m.I16(Nation.At(nation) + Nation.Capital)) + City.X);
            for (int f = 0; f < m.I16(FleetCount); f++)
                if (m.I16(Fleet.At(f) + Fleet.Owner) == nation && m.I16(Week) > -1 && m.I16(Fleet.At(f) + Fleet.Condition) == c) distance = 2000;
            if (distance < nearest) (found, nearest) = (c, distance);
        }
        return found;
    }

    /// <summary>Orders a fleet, original 0x44A004. The rest of its record keeps whatever was there.</summary>
    private void StartFleet(int nation, int city, int ships)
    {
        int fleet = Fleet.At(m.I16(FleetCount));
        Add16(FleetCount, 1);
        m.SetI16(fleet + Fleet.Owner, nation);
        m.SetI16(fleet + Fleet.Condition, city);
        m.SetI16(fleet + Fleet.Army, -1);
        m.SetI16(fleet + Fleet.Ships, ships);
        m.SetI16(fleet + Fleet.Countdown, 24);
        Add32(Nation.At(nation) + Nation.Treasury, ships * -10);
    }
}
