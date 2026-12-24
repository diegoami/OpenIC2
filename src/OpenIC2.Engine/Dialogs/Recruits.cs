using System.Text;
using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

public sealed partial class Game
{
    /// <summary>The part of 0x45B2BC that opens the recruiting dialog.</summary>
    public RecruitsDialog Recruiting() => new(this);

    /// <summary>
    /// Recruiting, mobilising and disbanding a nation's reserves. Its figures are original 0x454C10.
    /// </summary>
    public sealed class RecruitsDialog : Dialog
    {
        private readonly Game game;
        private readonly GameMemory m;
        private readonly List<int> cities = [];
        private readonly List<string> cityLines = [], unitLines = [];
        private readonly short[] slots = new short[Nation.RecruitCount];
        private int city = -1;
        private short type = -1, troops;
        private bool changed = true;

        /// <summary>Original 0x45489C, with its helper at 0x4544E0 that fills the list of cities.</summary>
        internal RecruitsDialog(Game game)
        {
            this.game = game;
            m = game.m;
            int nation = game.CurrentNationRecord, capital = m.I16(nation + Nation.Capital), withRecruits = 0;
            for (int i = 0; i < City.Count; i++)
            {
                short c = m.I16(nation + Nation.CityList + i * 2);
                if (c < 0) continue;
                bool recruits = Slots().Any(r => m.I16(r + Recruit.City) == c);
                if (recruits) withRecruits++;
                short fort = m.I16(City.At(c) + City.Fort);
                if (!recruits && (fort > 100 ? fort % 100 : fort) <= 74 && c != capital) continue;
                string name = game.TextAt(City.At(c));
                cityLines.Add(game.IsCapital(c) ? Capitals(name) : name);
                cities.Add(c);
            }

            // First the city with the most recruits, where the capital counts for one more.
            if (m.I16(Nation.RecruitAt(m.I16(CurrentNation), 0) + Recruit.Troops) == 0) city = capital;
            else
            {
                int most = -1;
                foreach (int c in cities)
                {
                    int count = Slots().Count(r => m.I16(r + Recruit.City) == c) + (c == capital ? 1 : 0);
                    if (count > most) (city, most) = (c, count);
                }
            }
            if (withRecruits > 1) AddAllCities();
            Shown = cities.LastIndexOf(city);
            ShowRecruits();
        }

        /// <summary>The chosen line in the list of cities.</summary>
        public int Shown { get; private set; }

        public override IReadOnlyList<int> Numbers => [city, type, type < 0 ? 0 : troops, changed ? 1 : 0, .. cities];

        public override IReadOnlyList<string> Figures =>
        [
            $"Create unit at {game.TextAt(City.At(city == -1 ? m.I16(game.CurrentNationRecord + Nation.Capital) : city))}",
            $"Units at {(city == -1 ? "all cities" : game.TextAt(City.At(city)))}",
            .. type < 0 ? (string[])[] :
            [
                game.UnitTypeName(type) + Padded(troops), $"{troops / 200 * m.I16(UnitType.At(type) + UnitType.RecruitPrice)}",
                $"{troops / 200 * m.I16(UnitType.At(type) + UnitType.Price)}",
            ],
        ];

        public override IReadOnlyList<IReadOnlyList<string>> Lists => [cityLines, unitLines];

        /// <summary>The entries of the queue in use.</summary>
        private IEnumerable<int> Slots() => Enumerable.Range(0, Nation.RecruitCount)
            .Select(i => Nation.RecruitAt(m.I16(CurrentNation), i)).Where(r => m.I16(r + Recruit.Troops) > 0);

        internal static string Capitals(string name) => string.Concat(name.Select(c => c is >= 'a' and <= 'z' ? (char)(c - 32) : c));

        private void AddAllCities()
        {
            cityLines.Insert(0, "All cities");
            cities.Insert(0, -1);
        }

        /// <summary>Original 0x45495C.</summary>
        private void ShowRecruits()
        {
            unitLines.Clear();
            for (int i = 0; i < Nation.RecruitCount; i++)
            {
                int r = Nation.RecruitAt(m.I16(CurrentNation), i);
                if (m.I16(r + Recruit.Troops) <= 0 || (city != -1 && m.I16(r + Recruit.City) != city)) continue;
                unitLines.Add(Line(m.I16(r + Recruit.Type), m.I16(r + Recruit.Troops), game.Grade(m.I16(r + Recruit.State) / 4), m.I16(r + Recruit.City)));
                slots[unitLines.Count - 1] = (short)i;
            }
        }

        private string Line(int unitType, int men, string state, int at) =>
            $"{game.UnitTypeName(unitType)}  {Money(men)}  {state}{(city == -1 ? "  " + game.TextAt(City.At(at)) : "")}";

        /// <summary>Original 0x454BDC.</summary>
        public void ChooseCity(int line)
        {
            if (line < 0) return;
            Shown = line;
            city = cities[line];
            ShowRecruits();
        }

        /// <summary>Original 0x454D5C.</summary>
        public void ChooseType(int unitType)
        {
            type = (short)unitType;
            troops = (short)(m.I16(UnitType.At(type) + UnitType.StandardSize) / 5);
        }

        /// <summary>Original 0x454DE0.</summary>
        public void ChangeSize(bool large, bool down)
        {
            if (type < 0) return;
            troops += (short)((large ? 1000 : 100) * (down ? -1 : 1));
            short largest = m.I16(UnitType.At(type) + UnitType.StandardSize);
            troops = Math.Max((short)(largest / 5), Math.Min(largest, troops));
        }

        /// <summary>Original 0x454E78. The treasury may go into debt.</summary>
        public void RecruitUnit()
        {
            int nation = game.CurrentNationRecord, owner = m.I16(CurrentNation);
            short capital = m.I16(nation + Nation.Capital);
            if (m.I16(Nation.RecruitAt(owner, Nation.RecruitCount - 1) + Recruit.Troops) >= 1)
                game.events.Refuse("You have reached your limit of 40 units.");
            else if (m.I16(nation + Nation.Mobilization) == 100) game.events.Refuse("Your mobilisation rate is already 100%.");
            else if (city >= 0 && m.I16(City.At(city) + City.Fort) <= 74 && city != capital)
                game.events.Refuse("This city's fortification has fallen below 75%.");
            else if (type >= 0)
            {
                changed = true;
                int slot = Enumerable.Range(0, Nation.RecruitCount).First(i => m.I16(Nation.RecruitAt(owner, i) + Recruit.Troops) == 0);
                int recruit = Nation.RecruitAt(owner, slot), at = city == -1 ? capital : city;
                m.SetI16(recruit + Recruit.Troops, troops);
                m.SetI16(recruit + Recruit.Type, type);
                m.SetI16(recruit + Recruit.State, 0);
                m.SetI16(recruit + Recruit.City, at);
                // An original bug: the line is added without its place in the queue. Until the list is filled again, whatever an
                // earlier list left there decides which unit the line stands for when it is mobilised or disbanded.
                unitLines.Add(Line(type, troops, "not ready", at));
                if (game.Fixed(Fixes.Recruits)) slots[unitLines.Count - 1] = (short)slot;

                game.Add32(nation + Nation.Treasury, -(troops / 200 * m.I16(UnitType.At(type) + UnitType.RecruitPrice)));
                short mobilization = (short)(troops * 1000 / m.I32(nation + Nation.Wealth) + m.I16(nation + Nation.Mobilization) + 1);
                m.SetI16(nation + Nation.Mobilization, Math.Min((short)100, mobilization));
                if (capital != city && cities[0] > -1)
                {
                    AddAllCities();
                    Shown++;
                }
            }
        }

        /// <summary>Sends the chosen units to armies next to their cities, original 0x4552A8.</summary>
        public void Mobilise(IReadOnlySet<int> chosen)
        {
            if (chosen.Count == 0) return;
            bool failed = false;
            for (int line = unitLines.Count - 1; line >= 0; line--)
            {
                if (!chosen.Contains(line)) continue;
                int slot = slots[line];
                if (m.I16(Nation.RecruitAt(m.I16(CurrentNation), slot) + Recruit.State) > 15 && !game.MobiliseUnit(m.I16(CurrentNation), slot)) failed = true;
            }
            if (failed) game.events.Refuse("You cannot mobilise a unit at this time.");
            ShowRecruits();
            game.events.RefreshWindows();
        }

        /// <summary>Original 0x4553B0.</summary>
        public void Disband(IReadOnlySet<int> chosen)
        {
            if (chosen.Count == 0 || !game.ConfirmDisband(chosen.Count)) return;
            for (int line = unitLines.Count - 1; line >= 0; line--)
            {
                if (!chosen.Contains(line)) continue;
                int slot = slots[line], mobilization = game.CurrentNationRecord + Nation.Mobilization;
                short men = m.I16(Nation.RecruitAt(m.I16(CurrentNation), slot) + Recruit.Troops);
                m.SetI16(mobilization, game.DemobilisedBy(m.I16(mobilization), men));
                game.RemoveRecruit(m.I16(CurrentNation), slot);
            }
            ShowRecruits();
            changed = true;
        }

        /// <summary>Original 0x4555A0.</summary>
        public void Accept()
        {
            if (changed) game.events.RefreshWindows();
            Closed = true;
        }
    }

    /// <summary>
    /// A recruit joins an army of its nation near its city, or a new one, original 0x44A4E0. False if there is no room.
    /// </summary>
    private bool MobiliseUnit(int nation, int slot)
    {
        int recruit = Nation.RecruitAt(nation, slot), city = City.At(m.I16(recruit + Recruit.City));
        int a = ArmyForRecruit(nation, city, m.I16(recruit + Recruit.Troops)), u = 0;
        if (a > -1) u = ArmyUnits(a);
        else a = CreateArmy(nation, m.I16(city + City.X), m.I16(city + City.Y));
        if (a == -1) return false;
        int unit = Army.UnitAt(a, u);
        m.SetI16(unit + Unit.Label, 0);
        m.SetI16(unit + Unit.Troops, m.I16(recruit + Recruit.Troops));
        m.SetI16(unit + Unit.Type, m.I16(recruit + Recruit.Type));
        m.SetI16(unit + Unit.Quality, m.I16(recruit + Recruit.State) / 4);
        NameUnit(a, u);
        RemoveRecruit(nation, slot);
        DrawArmy(a);
        return true;
    }

    /// <summary>
    /// The last of a nation's armies next to a city, or for a computer nation up to five cells away, if it has room.
    /// Otherwise -1, even if another army there has room. Original 0x44A120.
    /// </summary>
    private int ArmyForRecruit(int nation, int city, int troops)
    {
        int found = -1;
        for (int a = 0; a < m.I16(ArmyCount); a++)
        {
            if (m.I16(Army.At(a) + Army.Owner) != nation) continue;
            short distance = Distance(Army.At(a), city + City.X);
            if (distance == 1 || (m.U8(Nation.At(nation) + Nation.Human) == 0 && distance < 6)) found = a;
        }
        return found > -1 && ArmyUnits(found) != Army.UnitCount && ArmyTroops(found) + troops <= 100000 ? found : -1;
    }

    /// <summary>
    /// Names a regular unit after the first number its nation does not use for that type, at most 99, original 0x44A218.
    /// The name still in the unit's slot counts as used too.
    /// </summary>
    private void NameUnit(int a, int u)
    {
        int unit = Army.UnitAt(a, u);
        HashSet<int> used = [];
        for (int other = 0; other < m.I16(ArmyCount); other++)
        {
            if (m.I16(Army.At(other) + Army.Owner) != m.I16(Army.At(a) + Army.Owner)) continue;
            for (int i = 0; i < Army.UnitCount; i++)
            {
                int candidate = Army.UnitAt(other, i);
                if (i > 0 && m.I16(candidate + Unit.Troops) == 0) break;
                if (m.I16(candidate + Unit.Troops) > 0 && m.I16(candidate + Unit.Label) == 0
                    && m.I16(candidate + Unit.Type) == m.I16(unit + Unit.Type)) used.Add(LeadingNumber(m.At(candidate + Unit.Name, 24)));
            }
        }
        int number = 1;
        while (number < 99 && used.Contains(number)) number++;
        SetText(unit + Unit.Name, $"{Ordinal(number)}{BattalionNames[m.I16(unit + Unit.Type)]} Battalion");
    }

    private void SetText(int address, string text)
    {
        byte[] bytes = [.. Encoding.Latin1.GetBytes(text), 0];
        bytes.CopyTo(m.At(address, bytes.Length));
    }

    /// <summary>
    /// The number a text starts with, as the Delphi library's Val leaves it when it stops at the first other character,
    /// original 0x4028D0. A minus sign counts only if nothing follows the number.
    /// </summary>
    private static int LeadingNumber(ReadOnlySpan<byte> text)
    {
        int end = text.IndexOf((byte)0), i = 0;
        if (end >= 0) text = text[..end];
        while (i < text.Length && text[i] == ' ') i++;
        bool minus = i < text.Length && text[i] == '-';
        if (i < text.Length && text[i] is (byte)'-' or (byte)'+') i++;
        int radix = 10;
        if (i < text.Length && text[i] == '$') (radix, i) = (16, i + 1);
        uint value = 0;
        for (; i < text.Length; i++)
        {
            int digit = char.IsAsciiHexDigit((char)text[i]) ? Convert.ToInt32(((char)text[i]).ToString(), 16) : 99;
            if (digit >= radix || value > uint.MaxValue / 20) return (int)value;
            value = value * (uint)radix + (uint)digit;
        }
        return minus ? -(int)value : (int)value;
    }
}
