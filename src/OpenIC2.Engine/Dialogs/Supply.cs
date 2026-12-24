using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

public sealed partial class Game
{
    /// <summary>Original 0x446F50.</summary>
    public SupplyDialog? SupplyArmy(MapSelection s)
    {
        if (s.Fleet >= 0) s.Army = ArmyOfSelection(s);
        if (!IsOwnArmy(s.Army)) return null;
        short x = m.I16(Army.At(s.Army) + Army.X), y = m.I16(Army.At(s.Army) + Army.Y);
        return CityToSupplyFrom(x, y) >= 0 || CurrentFleetNextTo(x, y) >= 0 ? new(this, s) : null;
    }

    /// <summary>Original 0x4477FC. The army of the selection stays as it is, so the dialog may turn out to be about that.</summary>
    public SupplyDialog? SupplyFleet(MapSelection s)
    {
        if (!IsOwnFleet(s.Fleet)) return null;
        short x = m.I16(Fleet.At(s.Fleet) + Fleet.X), y = m.I16(Fleet.At(s.Fleet) + Fleet.Y);
        if (CityToSupplyFrom(x, y) >= 0) return new(this, s);
        int other = CurrentFleetNextTo(x, y);
        return other >= 0 && other != s.Fleet ? new(this, s) : null;
    }

    /// <summary>A city of the current nation next to a cell, or else one it is not at war with, or -1, original 0x4495C8.</summary>
    private int CityToSupplyFrom(int x, int y)
    {
        int found = CityOfNationNextTo(m.I16(CurrentNation), x, y);
        if (found != -1) return found;
        foreach (int c in CitiesNextTo(x, y))
            if (m.I16(Nation.At(m.I16(City.At(c) + City.Owner)) + Nation.Relations + m.I16(CurrentNation) * 2) != Relation.War) found = c;
        return found;
    }

    private IEnumerable<int> CitiesNextTo(int x, int y) =>
        CellsAround(x, y).Where(c => MapCode.IsCity(m.I16(Cell(c.X, c.Y)))).Select(c => FindCity(c.X, c.Y));

    private static IEnumerable<(int X, int Y)> CellsAround(int x, int y)
    {
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++) yield return Clamp(x + dx, y + dy);
    }

    /// <summary>
    /// The last fleet of the current nation next to a cell, itself included, or -1, original 0x449E50. The original looks
    /// only at the remainder of the map code by 16, so other signs can pass for a fleet.
    /// </summary>
    private int CurrentFleetNextTo(int x, int y)
    {
        int found = -1;
        foreach ((int cx, int cy) in CellsAround(x, y))
            if ((m.I16(Cell(cx, cy)) - MapCode.FirstFleet) % 16 == m.I16(CurrentNation)) found = FindFleet(cx, cy);
        return found;
    }

    /// <summary>
    /// Supplies and money for an army or a fleet, from cities and fleets next to it. This dialog has no Cancel: every click
    /// counts at once.
    /// Its figures are original 0x43F838.
    /// </summary>
    public sealed class SupplyDialog : Dialog
    {
        private readonly Game game;
        private readonly GameMemory m;
        private readonly bool forArmy;
        private readonly int army = -1, self = -1;
        private readonly short[] cities = [-1, -1], fleets = [-1, -1, -1];
        private short city = -1, fleet = -1, buying;
        private bool friendly;

        /// <summary>Original 0x43EDC0.</summary>
        internal SupplyDialog(Game game, MapSelection map)
        {
            (this.game, m, forArmy) = (game, game.m, map.Army >= 0);
            if (forArmy) army = map.Army;
            else self = map.Fleet;
            FindProviders();
            CheckProvider();
        }

        public override IReadOnlyList<int> Numbers =>
            [forArmy ? 1 : 0, friendly ? 1 : 0, cities[0], cities[1], fleets[0], fleets[1], fleets[2], city, fleet, army, self, buying];

        public override IReadOnlyList<string> Figures =>
        [
            $"{m.I16(TheirSupplies)}", $"{m.I16(OurSupplies)}", $"{buying}", $"{buying / 5}",
            city < 0 ? $"{m.I16(Fleet.At(fleet) + Fleet.Money)}" : Money(m.I32(game.CurrentTreasury)), $"{m.I16(OurMoney)}",
        ];

        public override IReadOnlyList<IReadOnlyList<string>> Lists =>
        [[
            .. cities.Where(c => c > -1).Select(c => game.TextAt(City.At(c))).Select(name => name.Length > 14 ? name[..14] : name),
            .. fleets.Where(f => f > -1).Select(_ => "fleet"),
        ]];

        private int Ours => forArmy ? Army.At(army) : Fleet.At(self);

        private int OurSupplies => Ours + (forArmy ? Army.Supplies : Fleet.Supplies);

        private int OurMoney => Ours + (forArmy ? Army.Money : Fleet.Money);

        private int TheirSupplies => city < 0 ? Fleet.At(fleet) + Fleet.Supplies : City.At(city) + City.Supplies;

        /// <summary>Room for more: a ton for every hundred men and one more, or eight for every ship.</summary>
        private short OurRoom => forArmy ? (short)(game.ArmyTroops(army) / 100 - m.I16(OurSupplies) + 1) : FleetRoom(self);

        private short FleetRoom(int f) => (short)(m.I16(Fleet.At(f) + Fleet.Ships) * 8 - m.I16(Fleet.At(f) + Fleet.Supplies));

        /// <summary>Original 0x43F468: two cities, the better stocked first, and up to three fleets.</summary>
        private void FindProviders()
        {
            short x = m.I16(Ours), y = m.I16(Ours + 2);
            foreach (int c in game.CitiesNextTo(x, y))
                if (!game.AtWarWithCurrent(m.I16(City.At(c) + City.Owner))) cities[cities[0] == -1 ? 0 : 1] = (short)c;
            foreach ((int cx, int cy) in CellsAround(x, y))
            {
                if (!MapCode.IsFleet(m.I16(Cell(cx, cy)))) continue;
                int f = game.FindFleet(cx, cy);
                if (m.I16(Fleet.At(f) + Fleet.Owner) == m.I16(CurrentNation) && f != self)
                    fleets[fleets[0] == -1 ? 0 : fleets[1] == -1 ? 1 : 2] = (short)f;
            }
            if (cities[1] > -1 && m.I16(City.At(cities[0]) + City.Supplies) < m.I16(City.At(cities[1]) + City.Supplies))
                (cities[0], cities[1]) = (cities[1], cities[0]);
            if (cities[0] > -1) city = cities[0];
            else fleet = fleets[0];
        }

        /// <summary>The part of original 0x43EFAC that is not drawing: supplies of one's own are free, others are bought.</summary>
        private void CheckProvider() => friendly = city < 0 || m.I16(City.At(city) + City.Owner) == m.I16(CurrentNation);

        /// <summary>
        /// Another line of the list, which has the cities first and then the fleets, original 0x43FB10. The original gets the
        /// fourth line wrong: with two cities it takes the third fleet for the second, and with one city the second fleet for
        /// the third. If there is no third fleet the dialog then deals with whatever lies in front of the fleets' table.
        /// </summary>
        public void ChooseProvider(int line)
        {
            if (line >= 0)
            {
                int first = cities.Count(c => c > -1);
                (city, fleet) = line < first ? (cities[line], (short)-1)
                    : ((short)-1, fleets[line == 3 ? (first == 2 ? 2 : 1) : line == 4 ? 2 : line - first]);
            }
            CheckProvider();
        }

        /// <summary>Original 0x43FC74.</summary>
        public void ChangeSupplies(bool large, bool down)
        {
            short moved = (short)(large ? 100 : 10);
            if (down)
            {
                moved = Math.Max((short)-moved, (short)-m.I16(OurSupplies));
                // Only an army giving to a fleet has to mind the fleet's room.
                if (forArmy && fleet > -1) moved = Math.Max(moved, (short)-FleetRoom(fleet));
                if (!friendly) moved = 0;
            }
            else moved = Math.Min(Math.Min(moved, m.I16(TheirSupplies)), OurRoom);
            game.Add16(OurSupplies, moved);
            game.Add16(TheirSupplies, -moved);
        }

        /// <summary>Original 0x43FE4C. Supplies cost a talent for five tons.</summary>
        public void ChangeBuying(bool large, bool down)
        {
            buying += (short)((large ? 100 : 10) * (down ? -1 : 1));
            buying = Math.Min(Math.Max((short)0, buying), m.I16(City.At(city) + City.Supplies));
            buying = Math.Min(Math.Min(buying, OurRoom), (short)(m.I16(OurMoney) * 5));
        }

        /// <summary>Original 0x43FF98.</summary>
        public void Buy()
        {
            game.Add16(OurSupplies, buying);
            game.Add16(City.At(city) + City.Supplies, -buying);
            int price = buying / 5;
            game.Add32(Nation.At(m.I16(City.At(city) + City.Owner)) + Nation.Treasury, price);
            game.Add16(OurMoney, -price);
            buying = 0;
        }

        /// <summary>
        /// Money from the treasury or, for an army, from the fleet beside it, and back; original 0x44005C. A fleet always deals
        /// with the treasury, whatever the dialog shows.
        /// </summary>
        public void ChangeMoney(bool large, bool down)
        {
            short moved = (short)(large ? 100 : 10);
            bool fromFleet = forArmy && fleet > -1;
            int theirs = Fleet.At(fleet) + Fleet.Money;
            if (down)
            {
                moved = Math.Min(moved, m.I16(OurMoney));
                if (fromFleet) moved = Math.Min(moved, (short)(1000 - m.I16(theirs)));
                moved = (short)-moved;
            }
            else
            {
                moved = Math.Min(moved, (short)(1000 - m.I16(OurMoney)));
                if (fromFleet) moved = Math.Min(moved, m.I16(theirs));
            }
            if (fromFleet) game.Add16(theirs, -moved);
            else game.Add32(game.CurrentTreasury, -moved);
            game.Add16(OurMoney, moved);
        }

        /// <summary>Original 0x440234.</summary>
        public void Accept() => Closed = true;
    }
}
