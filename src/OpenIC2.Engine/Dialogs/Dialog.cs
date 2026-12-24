using System.Text;
using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

/// <summary>
/// An open dialog. The original keeps the working numbers of an order in the window until OK; so do these classes. Their
/// methods are the window's buttons. Drawing is left to the caller.
/// </summary>
public abstract class Dialog
{
    /// <summary>The working numbers, for comparison with the original's window.</summary>
    public abstract IReadOnlyList<int> Numbers { get; }

    /// <summary>The figures on show, in the order in which the original writes them.</summary>
    public virtual IReadOnlyList<string> Figures => [];

    /// <summary>The lines of the dialog's lists.</summary>
    public virtual IReadOnlyList<IReadOnlyList<string>> Lists => [];

    public bool Closed { get; protected set; }

    /// <summary>Closes the dialog without giving the order.</summary>
    public virtual void Cancel() => Closed = true;
}

public sealed partial class Game
{
    private int CurrentTreasury => CurrentNationRecord + Nation.Treasury;

    private string TextAt(int address) => Encoding.Latin1.GetString(StringAt(address));

    private string UnitTypeName(int type) => TextAt(UnitType.At(type) + UnitType.Name);

    private string Grade(int grade) => TextAt(Grades + grade * 11);

    private static string Money(int value) => Encoding.ASCII.GetString(Amount(value));

    /// <summary>A number as the original lines it up in lists: three places in front for a sign, original 0x448F18.</summary>
    private static string Padded(int value) => value < 0 ? " -" + Money(value)[1..] : "   " + Money(value);

    /// <summary>The question asked before units are disbanded.</summary>
    private bool ConfirmDisband(int units) =>
        events.Confirm($"Are you sure you want to disband {units} unit{(units > 1 ? "s" : "")}.");

    /// <summary>What disbanding regulars does to mobilisation; the original counts one point and a share of the people.</summary>
    private short DemobilisedBy(short mobilization, short troops) => Math.Max((short)0,
        (short)(mobilization - 1 - (short)(troops * 1000 / m.I32(CurrentNationRecord + Nation.Wealth))));

    /// <summary>"1st", "12th" and so on, with the blank that follows.</summary>
    private static string Ordinal(int number) => number + (number % 100 is >= 11 and <= 13 ? 0 : number % 10) switch
    {
        1 => "st ",
        2 => "nd ",
        3 => "rd ",
        _ => "th ",
    };

    private static readonly string[] BattalionNames = ["Foot", "Guards", "Bowmen", "Lancers", "Dragoons"];

    /// <summary>An array of units outside the state: an army's record as a dialog works on it.</summary>
    internal sealed class ArmyCopy(byte[] record)
    {
        public byte[] Record => record;

        public short this[int field]
        {
            get => BitConverter.ToInt16(record, field);
            set => BitConverter.GetBytes(value).CopyTo(record, field);
        }

        public short Unit(int u, int field) => this[Army.Units + u * Army.UnitBytes + field];

        public void SetUnit(int u, int field, int value) => this[Army.Units + u * Army.UnitBytes + field] = (short)value;

        public Span<byte> UnitRecord(int u) => record.AsSpan(Army.Units + u * Army.UnitBytes, Army.UnitBytes);

        public string UnitName(int u)
        {
            Span<byte> name = UnitRecord(u)[OpenIC2.Engine.Unit.Name..];
            int end = name.IndexOf((byte)0);
            return Encoding.Latin1.GetString(end < 0 ? name : name[..end]);
        }

        /// <summary>Original 0x442E88.</summary>
        public int Troops => Enumerable.Range(0, Army.UnitCount).Sum(u => Unit(u, OpenIC2.Engine.Unit.Troops));

        /// <summary>Original 0x442EC0.</summary>
        public int UnitTotal => Enumerable.Range(0, Army.UnitCount).Count(u => Unit(u, OpenIC2.Engine.Unit.Troops) > 0);

        /// <summary>Takes a unit out; those behind it move up, original 0x442DD8 and original 0x4452C4.</summary>
        public void Remove(int u)
        {
            for (; u < Army.UnitCount - 1; u++) UnitRecord(u + 1).CopyTo(UnitRecord(u));
            SetUnit(Army.UnitCount - 1, OpenIC2.Engine.Unit.Troops, 0);
        }
    }

    private ArmyCopy CopyArmy(int a) => new(m.At(Army.At(a), ArmyBytes).ToArray());

    /// <summary>The lines for an army's units in the dialogs, original 0x441EE0.</summary>
    private List<string> UnitLines(ArmyCopy army)
    {
        List<string> lines = [];
        for (int u = 0; u < Army.UnitCount; u++)
            if (army.Unit(u, Unit.Troops) > 0)
                lines.Add($"{army.UnitName(u)}  {UnitTypeName(army.Unit(u, Unit.Type))}{Padded(army.Unit(u, Unit.Troops))}  {Grade(army.Unit(u, Unit.Quality))}");
        return lines;
    }

    /// <summary>The army an order on the unit map is about: the selected one, or the one aboard the selected fleet.</summary>
    private int ArmyOfSelection(MapSelection s) => s.Fleet < 0 ? s.Army : m.I16(Fleet.At(s.Fleet) + Fleet.Army);

    private bool IsOwnArmy(int a) => a > -1 && m.I16(Army.At(a) + Army.Owner) == m.I16(CurrentNation);

    private bool IsOwnFleet(int f) => f > -1 && m.I16(Fleet.At(f) + Fleet.Owner) == m.I16(CurrentNation);
}
