using System.Text;
using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

public sealed partial class Game
{
    /// <summary>Original 0x447644.</summary>
    public UnitsDialog? ChangeUnits(MapSelection s)
    {
        if (s.Fleet >= 0) s.Army = ArmyOfSelection(s);
        return IsOwnArmy(s.Army) ? new(this, s.Army) : null;
    }

    /// <summary>
    /// Renaming, splitting, joining and disbanding the units of an army. Its list is original 0x444AA8, Cancel is original 0x4453C8.
    /// </summary>
    public sealed class UnitsDialog : Dialog
    {
        private readonly Game game;
        private readonly GameMemory m;
        private readonly int number, city;
        private readonly ArmyCopy army;
        private short mobilization;

        /// <summary>Original 0x4449F4.</summary>
        internal UnitsDialog(Game game, int number)
        {
            (this.game, m, this.number) = (game, game.m, number);
            int record = Army.At(number);
            city = game.CityOfNationNextTo(m.I16(CurrentNation), m.I16(record + Army.X), m.I16(record + Army.Y));
            army = game.CopyArmy(number);
            mobilization = m.I16(game.CurrentNationRecord + Nation.Mobilization);
        }

        /// <summary>The dialog on top of this one, for one unit.</summary>
        public Dialog? Child { get; private set; }

        public override IReadOnlyList<int> Numbers =>
            [number, city, mobilization, .. Enumerable.Range(0, ArmyBytes / 2).Select(i => (int)army[i * 2])];

        public override IReadOnlyList<IReadOnlyList<string>> Lists => [game.UnitLines(army)];

        private int LastChosen(IReadOnlySet<int> chosen) =>
            Enumerable.Range(0, Army.UnitCount).Last(u => army.Unit(u, Unit.Troops) > 0 && chosen.Contains(u));

        /// <summary>Original 0x444BB0.</summary>
        public void Rename(IReadOnlySet<int> chosen)
        {
            Child = null;
            if (chosen.Count > 1) game.events.Refuse("You can only rename 1 unit at a time.");
            else if (chosen.Count == 1)
            {
                int u = LastChosen(chosen);
                if (army.Unit(u, Unit.Label) != 0) game.events.Refuse("You can only rename regular units.");
                else Child = new RenameDialog(army, u);
            }
        }

        /// <summary>Original 0x444CC4.</summary>
        public void Split(IReadOnlySet<int> chosen)
        {
            Child = null;
            if (chosen.Count > 1) game.events.Refuse("You can only split 1 unit at a time.");
            else if (chosen.Count == 1)
            {
                int u = LastChosen(chosen);
                if (army.Unit(u, Unit.Label) != 0) game.events.Refuse("You can only split regular units.");
                else if (army.Unit(Army.UnitCount - 1, Unit.Troops) >= 1) game.events.Refuse("This army already has 20 units.");
                else if (army.Unit(u, Unit.Troops) < m.I16(UnitType.At(army.Unit(u, Unit.Type)) + UnitType.StandardSize) * 2 / 5)
                    game.events.Refuse("This unit is too small to split.");
                else Child = new SplitDialog(game, number, army, u);
            }
        }

        /// <summary>Original 0x444E8C.</summary>
        public void Join(IReadOnlySet<int> chosen)
        {
            if (chosen.Count <= 1) return;
            List<int> units = [.. Enumerable.Range(0, Army.UnitCount).Where(u => army.Unit(u, Unit.Troops) > 0 && chosen.Contains(u))];
            List<int> regulars = [.. units.Where(u => army.Unit(u, Unit.Label) == 0)];
            if (regulars.Count < units.Count) game.events.Refuse("You can only join regular units together.");
            else if (regulars.Any(u => army.Unit(u, Unit.Type) != army.Unit(regulars[0], Unit.Type)))
                game.events.Refuse("You can only combine units of the same type.");
            else if (regulars.Sum(u => army.Unit(u, Unit.Troops)) > m.I16(UnitType.At(army.Unit(regulars[0], Unit.Type)) + UnitType.StandardSize))
                game.events.Refuse("These units are too large to be combined.");
            else
            {
                int troops = units.Sum(u => army.Unit(u, Unit.Troops)), quality = units.Sum(u => army.Unit(u, Unit.Quality));
                foreach (int u in Enumerable.Reverse(units)) if (u != units[0]) army.Remove(u);
                army.SetUnit(units[0], Unit.Troops, troops);
                army.SetUnit(units[0], Unit.Quality, quality / units.Count);
            }
        }

        /// <summary>Original 0x4450C8. Regulars go home only near a city of their nation.</summary>
        public void Disband(IReadOnlySet<int> chosen)
        {
            if (chosen.Count == 0 || !game.ConfirmDisband(chosen.Count)) return;
            if (!game.DisbandUnits(army, chosen, city, ref mobilization))
                game.events.Refuse("An army must be near its own city to disband a regular unit.");
        }

        /// <summary>Original 0x445378.</summary>
        public void Accept()
        {
            m.SetI16(game.CurrentNationRecord + Nation.Mobilization, mobilization);
            army.Record.CopyTo(m.At(Army.At(number), ArmyBytes));
            Closed = true;
        }
    }

    /// <summary>
    /// The part shared by 0x4450C8, 0x4428E0 and 0x442AFC. False if a regular unit had to stay for want of a city.
    /// </summary>
    private bool DisbandUnits(ArmyCopy army, IReadOnlySet<int> chosen, int city, ref short mobilization)
    {
        bool all = true;
        for (int u = Army.UnitCount - 1; u >= 0; u--)
        {
            if (army.Unit(u, Unit.Troops) <= 0 || !chosen.Contains(u)) continue;
            bool regular = army.Unit(u, Unit.Label) == 0;
            if (city == -1 && regular)
            {
                all = false;
                continue;
            }
            if (regular) mobilization = DemobilisedBy(mobilization, army.Unit(u, Unit.Troops));
            army.Remove(u);
        }
        return all;
    }

    /// <summary>A new name for a unit. Cancel is original 0x443FCC.</summary>
    public sealed class RenameDialog : Dialog
    {
        private readonly ArmyCopy army;
        private readonly int unit;

        /// <summary>Original 0x443E38.</summary>
        internal RenameDialog(ArmyCopy army, int unit) => (this.army, this.unit) = (army, unit);

        public override IReadOnlyList<int> Numbers => [unit];

        public override IReadOnlyList<string> Figures => [army.UnitName(unit)];

        /// <summary>Original 0x443F50. The original leaves the length to its input field; the slot has room for 23 letters.</summary>
        public void Accept(string name)
        {
            if (name.Length > 23) name = name[..23];
            byte[] text = [.. Encoding.Latin1.GetBytes(name), 0];
            text.CopyTo(army.UnitRecord(unit)[Unit.Name..]);
            Closed = true;
        }
    }

    /// <summary>One unit becomes two. Its figures are original 0x44437C, Cancel is original 0x4447B4.</summary>
    public sealed class SplitDialog : Dialog
    {
        private readonly Game game;
        private readonly GameMemory m;
        private readonly ArmyCopy army;
        private readonly int number, unit;
        private short stay, go;

        /// <summary>Original 0x444224.</summary>
        internal SplitDialog(Game game, int number, ArmyCopy army, int unit)
        {
            (this.game, m, this.number, this.army, this.unit) = (game, game.m, number, army, unit);
            stay = (short)(army.Unit(unit, Unit.Troops) / 2);
            go = (short)(army.Unit(unit, Unit.Troops) - stay);
        }

        public string UnitName => army.UnitName(unit);

        public override IReadOnlyList<int> Numbers => [unit, stay, go];

        public override IReadOnlyList<string> Figures => [Money(stay), Money(go)];

        /// <summary>Neither part goes below a fifth of the standard size, original 0x444418.</summary>
        public void Change(bool large, bool down)
        {
            short least = (short)(m.I16(UnitType.At(army.Unit(unit, Unit.Type)) + UnitType.StandardSize) / 5);
            short step = Math.Min((short)(large ? 1000 : 100), (short)((down ? stay : go) - least));
            if (down) step = (short)-step;
            stay += step;
            go -= step;
        }

        /// <summary>
        /// Original 0x4444CC. The new unit's number is one more than the count of the nation's units of that type, so a
        /// number can come up twice.
        /// </summary>
        public void Accept()
        {
            army.SetUnit(unit, Unit.Troops, stay);
            int free = Enumerable.Range(0, Army.UnitCount).First(u => army.Unit(u, Unit.Troops) == 0);
            short type = army.Unit(unit, Unit.Type);
            int count = Enumerable.Range(0, Army.UnitCount)
                .Count(u => army.Unit(u, Unit.Troops) > 0 && army.Unit(u, Unit.Label) == 0 && army.Unit(u, Unit.Type) == type);
            for (int a = 0; a < m.I16(ArmyCount); a++)
            {
                if (a == number || m.I16(Army.At(a) + Army.Owner) != m.I16(CurrentNation)) continue;
                for (int u = 0; u < Army.UnitCount; u++)
                {
                    int other = Army.UnitAt(a, u);
                    if (m.I16(other + Unit.Troops) > 0 && m.I16(other + Unit.Label) == 0 && m.I16(other + Unit.Type) == type) count++;
                }
            }
            army.SetUnit(free, Unit.Troops, go);
            army.SetUnit(free, Unit.Type, type);
            army.SetUnit(free, Unit.Label, 0);
            army.SetUnit(free, Unit.Quality, army.Unit(unit, Unit.Quality));
            byte[] name = [.. Encoding.ASCII.GetBytes($"{Ordinal(count + 1)}{BattalionNames[type]}  Battalion"), 0];
            // "14th Dragoons  Battalion" is too long for its slot and spills into the next one, as in the original. Behind the
            // last slot the original spills into its window, where nothing reads it.
            Span<byte> slot = army.Record.AsSpan(Army.Units + free * Army.UnitBytes + Unit.Name);
            name.AsSpan(0, Math.Min(name.Length, slot.Length)).CopyTo(slot);
            Closed = true;
        }
    }
}
