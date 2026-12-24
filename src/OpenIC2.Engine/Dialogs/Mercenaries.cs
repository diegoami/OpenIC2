using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

public sealed partial class Game
{
    /// <summary>Original 0x446FF4.</summary>
    public MercenariesDialog? HireMercenaries(MapSelection s)
    {
        if (s.Fleet >= 0) s.Army = ArmyOfSelection(s);
        int a = s.Army;
        if (!IsOwnArmy(a)) return null;
        int troops = ArmyTroops(a), city = CityOfMercenariesNextTo(a);
        if (city < 0) return null;
        if (m.I16(Army.UnitAt(a, Army.UnitCount - 1) + Unit.Troops) >= 1) events.Refuse("This army already has 20 units.");
        else if (troops > 100000) events.Refuse("This army cannot get any bigger.");
        else if (AtWarWithCurrent(m.I16(City.At(city) + City.Owner))) events.Refuse("You cannot recruit from an enemy city.");
        else if (m.I16(Army.At(a) + Army.Supplies) * 10000 / troops < 15)
            events.Refuse("No mercenaries will join an army with so few supplies.");
        else if (s.Fleet >= 0 && troops / 500 > m.I16(Fleet.At(s.Fleet) + Fleet.Ships)) events.Refuse("Your fleet cannot carry any more troops.");
        else return new(this, a, city);
        return null;
    }

    /// <summary>The city of the first mercenaries on offer next to an army, or -1, original 0x449D08.</summary>
    private int CityOfMercenariesNextTo(int a)
    {
        for (int i = 0; i < MercenaryCount; i++)
        {
            int unit = Mercenaries + i * MercenaryBytes;
            if (m.I16(unit + 8) < 0 || !NextTo(Army.At(a), m.I16(unit), m.I16(unit + 2))) continue;
            int city = FindCity(m.I16(unit), m.I16(unit + 2));
            if (city != -1) return city;
        }
        return -1;
    }

    public sealed class MercenariesDialog : Dialog
    {
        // The offers follow the 200 templates in memory, so the original counts them from there; so do these numbers.
        private const int FirstOffer = 201;
        private readonly Game game;
        private readonly GameMemory m;
        private readonly int army, city, fleet;
        private readonly short[] offers = new short[10];
        private readonly List<string> lines = [];
        private int chosen = -1;
        private string price = "";

        /// <summary>Original 0x440FEC.</summary>
        internal MercenariesDialog(Game game, int army, int city)
        {
            (this.game, m, this.army, this.city) = (game, game.m, army, city);
            int record = Army.At(army);
            fleet = m.I16(record + Army.Cell) == -1 ? game.FindFleet(m.I16(record + Army.X), m.I16(record + Army.Y)) : -1;
            Array.Fill(offers, (short)-1);
            int count = 0;
            for (int i = 0; i < MercenaryCount; i++)
            {
                int unit = Mercenaries + i * MercenaryBytes;
                if (m.I16(unit + 8) < 0 || m.I16(unit) != m.I16(City.At(city) + City.X) || m.I16(unit + 2) != m.I16(City.At(city) + City.Y)) continue;
                offers[count] = (short)(FirstOffer + i);
                count = Math.Min(9, count + 1);
            }
            foreach (short offer in offers)
                if (offer > -1)
                    lines.Add($"{game.TextAt(MercenaryNames + Offer(offer, 4) * 20)}  {game.UnitTypeName(Offer(offer, 6))}  "
                        + $"{Money(Offer(offer, 8))}  {game.Grade(Offer(offer, 10))}");
        }

        public override IReadOnlyList<int> Numbers => [army, city, fleet, chosen, .. offers.Select(o => (int)o)];

        public override IReadOnlyList<string> Figures => [$"Units at {game.TextAt(City.At(city))}", price];

        public override IReadOnlyList<IReadOnlyList<string>> Lists => [lines];

        private short Offer(int offer, int field) => m.I16(MercenaryTemplates + offer * MercenaryBytes + field);

        /// <summary>Original 0x441274.</summary>
        public void Choose(int line)
        {
            if (line < 0) return;
            chosen = line;
            int offer = offers[line];
            price = $"{Offer(offer, 8) * m.I16(UnitType.At(Offer(offer, 6)) + UnitType.Price) * Offer(offer, 10) / 1000}";
        }

        /// <summary>
        /// Original 0x441360. The army must be able to pay a season's wages, rounded otherwise than the price on show; the
        /// money stays in its purse. After a unit has joined, the next one in the list counts as chosen.
        /// </summary>
        public void Recruit()
        {
            if (chosen < 0) return;
            int offer = offers[chosen];
            short troops = Offer(offer, 8), wages = (short)((short)(troops * m.I16(UnitType.At(Offer(offer, 6)) + UnitType.Price) / 1000) * Offer(offer, 10));
            if (m.I16(Army.At(army) + Army.Money) < wages) game.events.Refuse("Your army has too little money to pay these mercenaries.");
            else if (game.ArmyTroops(army) + troops > 100000) game.events.Refuse("An army can not contain more than 100,000 troops.");
            else if (fleet > -1 && (game.ArmyTroops(army) + troops) / 500 > m.I16(Fleet.At(fleet) + Fleet.Ships))
                game.events.Refuse("This fleet has too little space for these mercenaries.");
            else
            {
                int u = game.ArmyUnits(army), unit = Army.UnitAt(army, u);
                short label = Offer(offer, 4);
                m.SetI16(unit + Unit.Label, label);
                game.CopyString(MercenaryNames + label * 20, unit + Unit.Name);
                m.SetI16(unit + Unit.Troops, troops);
                m.SetI16(unit + Unit.Type, Offer(offer, 6));
                m.SetI16(unit + Unit.Quality, Offer(offer, 10));
                game.DrawArmy(army);
                m.SetI16(MercenaryTemplates + offer * MercenaryBytes + 8, -1);
                offers[chosen] = -1;
                for (int i = chosen; i < 9; i++) (offers[i], offers[i + 1]) = (offers[i + 1], offers[i]);
                if (chosen < lines.Count) lines.RemoveAt(chosen);
                price = "0";
                if (u == Army.UnitCount - 1 || offers[0] == -1) Accept();
            }
        }

        /// <summary>Original 0x4416C8.</summary>
        public void Accept() => Closed = true;
    }
}
