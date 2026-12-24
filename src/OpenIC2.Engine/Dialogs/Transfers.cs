using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

public sealed partial class Game
{
    /// <summary>Original 0x447288.</summary>
    public ArmiesDialog? TransferBetweenArmies(MapSelection s)
    {
        int a = ArmyOfSelection(s);
        return IsOwnArmy(a) && OwnArmyNextTo(a) >= 0 ? new(this, s, a) : null;
    }

    /// <summary>Starts a new army beside this one and opens the same dialog, original 0x44755C.</summary>
    public ArmiesDialog? SplitArmy(MapSelection s)
    {
        int a = ArmyOfSelection(s);
        if (!IsOwnArmy(a)) return null;
        if (m.I16(Army.UnitAt(a, 1) + Unit.Troops) == 0)
        {
            events.Refuse("You can not split an army containing only 1 unit.");
            return null;
        }
        return CreateArmy(m.I16(CurrentNation), m.I16(Army.At(a) + Army.X), m.I16(Army.At(a) + Army.Y)) >= 0 ? new(this, s, a) : null;
    }

    /// <summary>
    /// How much of something moves with one click of a spin button: at most the step, what the giver has, and the room the
    /// taker has. Down means from the first to the second.
    /// </summary>
    private static short Moved(short step, bool down, short first, short second, short roomFirst, short roomSecond) => down
        ? (short)-Math.Min(step, Math.Min(roomSecond, first))
        : Math.Min(step, Math.Min(roomFirst, second));

    /// <summary>Units, supplies and money between two armies. Its figures are original 0x441FF8, its lists original 0x441E94.</summary>
    public sealed class ArmiesDialog : Dialog
    {
        private readonly Game game;
        private readonly GameMemory m;
        private readonly MapSelection map;
        private readonly int firstNumber, secondNumber, firstFleet, secondFleet, city;
        private readonly ArmyCopy first, second;
        private readonly bool splitting;
        private short mobilization;

        /// <summary>Original 0x441C24, with its helper, original 0x441B50, that finds the other army: an empty one goes first.</summary>
        internal ArmiesDialog(Game game, MapSelection map, int army)
        {
            (this.game, m, this.map, firstNumber, firstFleet) = (game, game.m, map, army, map.Fleet < 0 ? -1 : map.Fleet);
            int record = Army.At(army);
            secondNumber = -1;
            for (int a = 0; a < m.I16(ArmyCount); a++)
            {
                if (a == army || m.I16(Army.At(a) + Army.Owner) != m.I16(record + Army.Owner)
                    || !game.NextTo(record, m.I16(Army.At(a) + Army.X), m.I16(Army.At(a) + Army.Y))) continue;
                bool empty = m.I16(Army.UnitAt(a, 0) + Unit.Troops) == 0;
                if (empty) splitting = true;
                if (empty || !splitting) secondNumber = a;
            }
            int other = Army.At(secondNumber);
            secondFleet = m.I16(other + Army.Cell) < 0 ? game.FindFleet(m.I16(other + Army.X), m.I16(other + Army.Y)) : -1;
            city = game.CityOfNationNextTo(m.I16(CurrentNation), m.I16(record + Army.X), m.I16(record + Army.Y));
            (first, second) = (game.CopyArmy(firstNumber), game.CopyArmy(secondNumber));
            mobilization = m.I16(game.CurrentNationRecord + Nation.Mobilization);
        }

        public override IReadOnlyList<int> Numbers =>
        [
            firstNumber, secondNumber, city, mobilization, firstFleet, secondFleet, splitting ? 1 : 0,
            .. Enumerable.Range(0, ArmyBytes / 2).Select(i => (int)first[i * 2]),
            .. Enumerable.Range(0, ArmyBytes / 2).Select(i => (int)second[i * 2]),
        ];

        public override IReadOnlyList<string> Figures =>
            [$"{first[Army.Supplies]}", $"{first[Army.Money]}", $"{second[Army.Supplies]}", $"{second[Army.Money]}", Size(first), Size(second)];

        public override IReadOnlyList<IReadOnlyList<string>> Lists => [game.UnitLines(first), game.UnitLines(second)];

        private static string Size(ArmyCopy army) => army.Unit(0, Unit.Troops) == 0 ? " "
            : $"{army.UnitTotal} unit{(army.UnitTotal == 1 ? "" : "s")}    {Padded(army.Troops)} troops";

        /// <summary>Room for supplies, a ton for every hundred men and one more, the helper at 0x442310.</summary>
        private static short Room(ArmyCopy army) => Math.Max((short)0, (short)(army.Troops / 100 - army[Army.Supplies] + 1));

        /// <summary>Original 0x44235C.</summary>
        public void ChangeSupplies(bool large, bool down)
        {
            short moved = Moved((short)(large ? 100 : 10), down, first[Army.Supplies], second[Army.Supplies], Room(first), Room(second));
            first[Army.Supplies] += moved;
            second[Army.Supplies] -= moved;
        }

        /// <summary>Original 0x442448.</summary>
        public void ChangeMoney(bool large, bool down)
        {
            short moved = Moved((short)(large ? 100 : 10), down, first[Army.Money], second[Army.Money],
                (short)(1000 - first[Army.Money]), (short)(1000 - second[Army.Money]));
            first[Army.Money] += moved;
            second[Army.Money] -= moved;
        }

        /// <summary>Original 0x442500 from the first army, original 0x4426F0 from the second.</summary>
        public void Transfer(bool fromFirst, IReadOnlySet<int> chosen)
        {
            if (chosen.Count == 0) return;
            (ArmyCopy from, ArmyCopy to, int fleet) = fromFirst ? (first, second, secondFleet) : (second, first, firstFleet);
            bool full = false, tooLarge = false, noShips = false;
            for (int u = Army.UnitCount - 1; u >= 0; u--)
            {
                short troops = from.Unit(u, Unit.Troops);
                if (troops <= 0 || !chosen.Contains(u)) continue;
                if (to.Unit(Army.UnitCount - 1, Unit.Troops) >= 1) full = true;
                else if (to.Troops + troops > 100000) tooLarge = true;
                else if (fleet > -1 && (to.Troops + troops) / 500 > m.I16(Fleet.At(fleet) + Fleet.Ships)) noShips = true;
                else
                {
                    from.UnitRecord(u).CopyTo(to.UnitRecord(to.UnitTotal));        // original 0x442D18
                    to[Army.Moves] = 0;
                    from.Remove(u);
                }
            }
            if (full) game.events.Refuse("This army already has 20 units.");
            else if (tooLarge) game.events.Refuse("An army can not hold more than 100,000 troops.");
            if (noShips) game.events.Refuse("This fleet can not carry any more troops.");
        }

        /// <summary>Original 0x4428E0 for the first army, original 0x442AFC for the second.</summary>
        public void Disband(bool ofFirst, IReadOnlySet<int> chosen)
        {
            if (chosen.Count == 0 || !game.ConfirmDisband(chosen.Count)) return;
            if (!game.DisbandUnits(ofFirst ? first : second, chosen, city, ref mobilization))
                game.events.Refuse("An army must be near its own city to disband a regular unit.");
        }

        /// <summary>Original 0x442EF8.</summary>
        public void Accept()
        {
            m.SetI16(game.CurrentNationRecord + Nation.Mobilization, mobilization);
            foreach ((int number, ArmyCopy army) in ((int, ArmyCopy)[])[(firstNumber, first), (secondNumber, second)])
            {
                army.Record.CopyTo(m.At(Army.At(number), ArmyBytes));
                game.DrawArmy(number);
            }
            PassOnSupplies(firstNumber, secondNumber);
            PassOnSupplies(secondNumber, firstNumber);
            if (m.I16(Army.UnitAt(firstNumber, 0) + Unit.Troops) == 0)
            {
                map.Army = secondNumber;
                (map.X, map.Y) = (m.I16(Army.At(secondNumber) + Army.X), m.I16(Army.At(secondNumber) + Army.Y));
                game.TakeGoods(Army.At(secondNumber), Army.At(firstNumber));
                game.RemoveArmy(firstNumber);
            }
            if (m.I16(Army.UnitAt(secondNumber, 0) + Unit.Troops) == 0)
            {
                game.TakeGoods(Army.At(firstNumber), Army.At(secondNumber));
                game.RemoveArmy(secondNumber);
            }
            Closed = true;
        }

        /// <summary>What an army cannot carry goes to the other one.</summary>
        private void PassOnSupplies(int from, int to)
        {
            short room = (short)(game.ArmyTroops(from) / 100), supplies = m.I16(Army.At(from) + Army.Supplies);
            if (supplies <= room) return;
            game.Add16(Army.At(to) + Army.Supplies, supplies - room);
            game.Add16(Army.At(from) + Army.Supplies, room - supplies);
        }

        /// <summary>Original 0x4430B0. The army started for a split goes away again.</summary>
        public override void Cancel()
        {
            if (splitting) game.RemoveArmy(secondNumber);
            Closed = true;
        }
    }

    /// <summary>Original 0x4479F4.</summary>
    public FleetsDialog? TransferBetweenFleets(MapSelection s) =>
        IsOwnFleet(s.Fleet) && OwnFleetNextTo(s.Fleet) >= 0 ? new(this, s) : null;

    /// <summary>Original 0x447CAC, with its helper at 0x447C04 that starts the new fleet.</summary>
    public FleetsDialog? SplitFleet(MapSelection s)
    {
        if (!IsOwnFleet(s.Fleet)) return null;
        int fleet = Fleet.At(s.Fleet);
        if (m.I16(fleet + Fleet.Ships) < 20)
        {
            events.Refuse("You can not split a fleet containing less than 20 ships.");
            return null;
        }
        if (m.I16(fleet + Fleet.Army) >= 0)
        {
            events.Refuse("You can not split a fleet carrying an army.");
            return null;
        }
        (int x, int y) = FreeCellNextTo(m.I16(fleet + Fleet.X), m.I16(fleet + Fleet.Y), land: false);
        if (x < 0 || m.I16(FleetCount) >= 98)
        {
            events.Refuse("You can not make any more fleets at this time.");
            return null;
        }
        int other = Fleet.At(m.I16(FleetCount));
        Add16(FleetCount, 1);
        m.SetI16(other + Fleet.X, x);
        m.SetI16(other + Fleet.Y, y);
        m.SetI16(other + Fleet.Owner, m.I16(CurrentNation));
        foreach (int field in (ReadOnlySpan<int>)[Fleet.Ships, Fleet.Moves, Fleet.Supplies, Fleet.Money, Fleet.Cell]) m.SetI16(other + field, 0);
        m.SetI16(other + Fleet.Condition, m.I16(fleet + Fleet.Condition));
        m.SetI16(other + Fleet.Army, -1);
        m.SetI16(other + Fleet.Countdown, -1);
        return new(this, s);
    }

    /// <summary>Ships, supplies and money between two fleets. Its figures are original 0x443748.</summary>
    public sealed class FleetsDialog : Dialog
    {
        private readonly Game game;
        private readonly GameMemory m;
        private readonly MapSelection map;
        private readonly int firstNumber, secondNumber;
        private readonly bool splitting;
        private readonly short[] first, second;

        /// <summary>Original 0x44356C, with its helper, original 0x443494, that finds the other fleet: an empty one goes first.</summary>
        internal FleetsDialog(Game game, MapSelection map)
        {
            (this.game, m, this.map, firstNumber) = (game, game.m, map, map.Fleet);
            int record = Fleet.At(firstNumber);
            secondNumber = -1;
            for (int f = 0; f < m.I16(FleetCount); f++)
            {
                int other = Fleet.At(f);
                if (f == firstNumber || m.I16(other + Fleet.Owner) != m.I16(record + Fleet.Owner) || m.I16(other + Fleet.Countdown) != -1
                    || !game.NextTo(record, m.I16(other + Fleet.X), m.I16(other + Fleet.Y))) continue;
                bool empty = m.I16(other + Fleet.Ships) == 0;
                if (empty) splitting = true;
                if (empty || !splitting) secondNumber = f;
            }
            (first, second) = (Copy(firstNumber), Copy(secondNumber));
        }

        private short[] Copy(int f) => [.. Enumerable.Range(0, FleetBytes / 2).Select(i => m.I16(Fleet.At(f) + i * 2))];

        public override IReadOnlyList<int> Numbers =>
            [firstNumber, secondNumber, splitting ? 1 : 0, .. first.Select(v => (int)v), .. second.Select(v => (int)v)];

        public override IReadOnlyList<string> Figures =>
        [
            $"{first[Fleet.Ships / 2]}", $"{second[Fleet.Ships / 2]}", $"{first[Fleet.Supplies / 2]}", $"{first[Fleet.Money / 2]}",
            $"{second[Fleet.Supplies / 2]}", $"{second[Fleet.Money / 2]}",
        ];

        private void Change(int field, short step, bool down, short roomFirst, short roomSecond)
        {
            short moved = Moved(step, down, first[field / 2], second[field / 2], roomFirst, roomSecond);
            first[field / 2] += moved;
            second[field / 2] -= moved;
        }

        /// <summary>Original 0x443924.</summary>
        public void ChangeShips(bool large, bool down) =>
            Change(Fleet.Ships, (short)(large ? 10 : 1), down, (short)(100 - first[Fleet.Ships / 2]), (short)(100 - second[Fleet.Ships / 2]));

        /// <summary>
        /// Original 0x4439DC. It limits each click to what the ships could carry, not to the room that is left, so a fleet
        /// can end up with more.
        /// </summary>
        public void ChangeSupplies(bool large, bool down) => Change(Fleet.Supplies, (short)(large ? 100 : 10), down,
            (short)(first[Fleet.Ships / 2] * 8), (short)(second[Fleet.Ships / 2] * 8));

        /// <summary>Original 0x443A90.</summary>
        public void ChangeMoney(bool large, bool down) => Change(Fleet.Money, (short)(large ? 100 : 10), down,
            (short)(1000 - first[Fleet.Money / 2]), (short)(1000 - second[Fleet.Money / 2]));

        /// <summary>Original 0x443B48.</summary>
        public void Accept()
        {
            foreach ((int number, short[] fleet) in ((int, short[])[])[(firstNumber, first), (secondNumber, second)])
            {
                for (int i = 0; i < fleet.Length; i++) m.SetI16(Fleet.At(number) + i * 2, fleet[i]);
                game.DrawFleet(number);
            }
            if (m.I16(Fleet.At(firstNumber) + Fleet.Ships) == 0)
            {
                map.Fleet = secondNumber;
                (map.X, map.Y) = (m.I16(Fleet.At(secondNumber) + Fleet.X), m.I16(Fleet.At(secondNumber) + Fleet.Y));
                Empty(firstNumber, secondNumber);
            }
            if (m.I16(Fleet.At(secondNumber) + Fleet.Ships) == 0) Empty(secondNumber, firstNumber);
            Closed = true;
        }

        private void Empty(int from, int to)
        {
            foreach (int field in (ReadOnlySpan<int>)[Fleet.Money, Fleet.Supplies]) game.Add16(Fleet.At(to) + field, m.I16(Fleet.At(from) + field));
            game.RemoveFleet(from);
        }

        /// <summary>Original 0x443C58.</summary>
        public override void Cancel()
        {
            if (splitting) game.RemoveFleet(secondNumber);
            Closed = true;
        }
    }
}
