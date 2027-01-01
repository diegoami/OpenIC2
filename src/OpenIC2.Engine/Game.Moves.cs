using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

public sealed partial class Game
{
    private const int Blocked = 10;     // a cost that no step may reach

    private short MoveCost(int code) => m.I16(MoveCosts + code * 14);

    private int CurrentNationRecord => Nation.At(m.I16(CurrentNation));

    private bool CurrentIsHuman => m.U8(CurrentNationRecord + Nation.Human) != 0;

    private bool AtWarWithCurrent(int nation) => m.I16(CurrentNationRecord + Nation.Relations + nation * 2) == Relation.War;

    /// <summary>
    /// An army of the current nation walks towards a cell. Next to it, and with moves left, it enters, attacks an enemy
    /// there, or draws supplies from a city that is not an enemy's. Original 0x44D734.
    /// </summary>
    public void MoveArmy(int a, int x, int y)
    {
        int army = Army.At(a);
        // The original would never return from an order to stay where it is; its own screens never give one.
        if (m.I16(army + Army.X) == x && m.I16(army + Army.Y) == y) return;
        while (true)
        {
            (short X, short Y, short Moves) before = (m.I16(army + Army.X), m.I16(army + Army.Y), m.I16(army + Army.Moves));
            Walk(army, x, y, StepArmy);
            if (Math.Max(Math.Abs(m.I16(army + Army.X) - x), Math.Abs(m.I16(army + Army.Y) - y)) != 1) return;
            short code = m.I16(Cell(x, y)), moves = m.I16(army + Army.Moves);
            if (MapCode.IsLand(code) && moves > MoveCost(code))
            {
                // On the first row and column of the map no step is ever allowed. The original tries again without end
                // and runs out of memory; the port gives up.
                if (before == (m.I16(army + Army.X), m.I16(army + Army.Y), moves)) return;
                continue;
            }
            if (MapCode.IsCity(code))
            {
                int c = FindCity(x, y);
                if (!AtWarWithCurrent(m.I16(City.At(c) + City.Owner))) SupplyFromCity(c, a);
                else if (moves > 0) AttackCity(a, c);
            }
            else if (MapCode.IsArmy(code))
            {
                int other = FindArmy(x, y);
                if (AtWarWithCurrent(m.I16(Army.At(other) + Army.Owner)) && moves > 0) AttackArmy(a, other);
            }
            return;
        }
    }

    /// <summary>A fleet of the current nation sails towards a cell, original 0x44E094.</summary>
    public void MoveFleet(int f, int x, int y)
    {
        int fleet = Fleet.At(f);
        if (m.I16(fleet + Fleet.X) != x || m.I16(fleet + Fleet.Y) != y) Walk(fleet, x, y, StepFleet);
    }

    /// <summary>One step of a unit, given its record and the state of its walk. False ends the walk.</summary>
    private delegate bool Step(int unit, in Line line);

    /// <summary>The point a walk has reached on the straight line to its target.</summary>
    private readonly record struct Line(short X, short Y, int TargetX, int TargetY, int SignX, int SignY, bool Steep);

    /// <summary>
    /// Follows a straight line, drawn in Bresenham's way. The loop shared by 0x44D734 and 0x44E094; both keep a unit's
    /// position in the first two words of its record.
    /// </summary>
    private void Walk(int unit, int targetX, int targetY, Step step)
    {
        short x = m.I16(unit), y = m.I16(unit + 2);
        short major = (short)Math.Abs(targetX - x), minor = (short)Math.Abs(targetY - y);
        int signX = Math.Sign(targetX - x), signY = Math.Sign(targetY - y);
        bool steep = minor > major;
        if (steep) (major, minor) = (minor, major);

        short error = (short)(minor * 2 - major);
        for (int done = 1; done <= major; done++)
        {
            while (error >= 0)
            {
                if (steep) x += (short)signX;
                else y += (short)signY;
                error -= (short)(major * 2);
                if (error > 0 && !step(unit, new(x, y, targetX, targetY, signX, signY, steep))) return;
            }
            if (steep) y += (short)signY;
            else x += (short)signX;
            error += (short)(minor * 2);
            if (!step(unit, new(x, y, targetX, targetY, signX, signY, steep))) return;
        }
    }

    /// <summary>
    /// The cell for the next step: the point on the line, or one of its two neighbours if that is cheaper.
    /// </summary>
    private (int X, int Y) ChooseStep(int unit, in Line line, Func<int, int, Line, short> cost)
    {
        if (line.X == line.TargetX && line.Y == line.TargetY) return (line.X, line.Y);
        short ux = m.I16(unit), uy = m.I16(unit + 2);
        (int X, int Y) one, two;
        if (line.SignX == 0) (one, two) = ((line.X + 1, line.Y), (line.X - 1, line.Y));
        else if (line.SignY == 0) (one, two) = ((line.X, line.Y + 1), (line.X, line.Y - 1));
        else
        {
            (one, two) = ((ux + line.SignX, uy), (ux, uy + line.SignY));
            if (line.Steep) (one, two) = (two, one);
        }
        short direct = cost(line.X, line.Y, line), first = cost(one.X, one.Y, line), second = cost(two.X, two.Y, line);
        if (first >= direct && second >= direct) return (line.X, line.Y);
        return second >= first ? one : two;
    }

    /// <summary>Whether a cell is next to both the unit and the point on its line.</summary>
    private bool InReach(int unit, int x, int y, in Line line) =>
        Math.Abs(line.X - x) <= 1 && Math.Abs(line.Y - y) <= 1 && Math.Abs(m.I16(unit) - x) <= 1 && Math.Abs(m.I16(unit + 2) - y) <= 1;

    /// <summary>Original 0x44D31C. The first row and column count as outside the map: an original bug.</summary>
    private short ArmyStepCost(int army, int x, int y, in Line line)
    {
        if (x is <= 0 or >= MapWidth || y is <= 0 or >= MapHeight) return Blocked;
        short code = m.I16(Cell(x, y));
        return InReach(army, x, y, line) && MapCode.IsLand(code) ? MoveCost(code) : (short)Blocked;
    }

    /// <summary>Original 0x44DCAC. Unlike armies, fleets are not kept inside the map.</summary>
    private short FleetStepCost(int fleet, int x, int y, in Line line)
    {
        short code = m.I16(Cell(x, y));
        return InReach(fleet, x, y, line) && code < MapCode.FirstLand ? MoveCost(code) : (short)Blocked;
    }

    /// <summary>Original 0x44D420.</summary>
    private bool StepArmy(int army, in Line line)
    {
        (int x, int y) = ChooseStep(army, line, (cx, cy, l) => ArmyStepCost(army, cx, cy, l));
        short code = m.I16(Cell(x, y));
        if (!MapCode.IsLand(code) || MoveCost(code) > m.I16(army + Army.Moves) || ArmyStepCost(army, x, y, line) >= Blocked)
        {
            // A computer nation gives up the rest of its moves when the next step costs too much.
            if (!CurrentIsHuman && MapCode.IsLand(code) && MoveCost(code) > m.I16(army + Army.Moves)) m.SetI16(army + Army.Moves, 0);
            return false;
        }
        (int X, int Y) previous = (m.I16(army + Army.X), m.I16(army + Army.Y));
        int from = Cell(previous.X, previous.Y);
        short sign = m.I16(from);
        m.SetI16(from, m.I16(army + Army.Cell));
        m.SetI16(army + Army.Cell, code);
        m.SetI16(army + Army.X, x);
        m.SetI16(army + Army.Y, y);
        m.SetI16(Cell(x, y), sign);
        Add16(army + Army.Moves, -MoveCost(code));
        if (CurrentIsHuman) events.PlaySound(1);
        else events.ComputerMoved(previous, (x, y));
        return true;
    }

    /// <summary>Original 0x44DD70.</summary>
    private bool StepFleet(int fleet, in Line line)
    {
        (int x, int y) = ChooseStep(fleet, line, (cx, cy, l) => FleetStepCost(fleet, cx, cy, l));
        short code = m.I16(Cell(x, y));
        if (code >= MapCode.FirstLand || MoveCost(code) > m.I16(fleet + Fleet.Moves) || FleetStepCost(fleet, x, y, line) >= Blocked)
        {
            if (!CurrentIsHuman && code < MapCode.FirstLand && MoveCost(code) > m.I16(fleet + Fleet.Moves)) m.SetI16(fleet + Fleet.Moves, 0);
            return false;
        }
        (int X, int Y) previous = (m.I16(fleet + Fleet.X), m.I16(fleet + Fleet.Y));
        int from = Cell(previous.X, previous.Y);
        short sign = m.I16(from);
        m.SetI16(from, m.I16(fleet + Fleet.Cell));
        m.SetI16(fleet + Fleet.X, x);
        m.SetI16(fleet + Fleet.Y, y);
        m.SetI16(fleet + Fleet.Cell, m.I16(Cell(x, y)));
        m.SetI16(Cell(x, y), sign);
        Add16(fleet + Fleet.Moves, -MoveCost(code));
        if (m.I16(fleet + Fleet.Army) > -1)
        {
            int army = Army.At(m.I16(fleet + Fleet.Army));
            m.SetI16(army + Army.X, x);
            m.SetI16(army + Army.Y, y);
        }
        if (CurrentIsHuman) events.PlaySound(2);
        else events.ComputerMoved(previous, (x, y));
        return true;
    }

    /// <summary>
    /// An army fills up at a city, paying unless the city is its own. At home it also evens out its purse with the treasury.
    /// Original 0x44F6D8.
    /// </summary>
    private void SupplyFromCity(int c, int a)
    {
        int city = City.At(c), army = Army.At(a);
        short amount = Math.Min((short)(ArmyTroops(a) / 100 - m.I16(army + Army.Supplies)), m.I16(city + City.Supplies));
        int treasury = Nation.At(m.I16(army + Army.Owner)) + Nation.Treasury;
        if (m.I16(city + City.Owner) != m.I16(army + Army.Owner))
        {
            amount = Math.Min(amount, (short)(m.I16(army + Army.Money) / 5));
            int price = amount / 5;
            Add16(army + Army.Money, -price);
            Add32(Nation.At(m.I16(city + City.Owner)) + Nation.Treasury, price);
        }
        else
        {
            if (m.I16(army + Army.Money) > 1000)
            {
                Add32(treasury, m.I16(army + Army.Money) - 1000);
                m.SetI16(army + Army.Money, 1000);
            }
            if (m.I16(army + Army.Money) < 500 && m.I32(treasury) > 0)
            {
                Add16(army + Army.Money, 500);
                Add32(treasury, -500);
            }
        }
        Add16(army + Army.Supplies, amount);
        Add16(city + City.Supplies, -amount);
    }

    /// <summary>
    /// An army goes aboard a fleet, original 0x44B79C. A computer nation leaves behind what the ships cannot carry.
    /// </summary>
    public void Embark(int a, int f)
    {
        int army = Army.At(a), fleet = Fleet.At(f);
        m.SetI16(fleet + Fleet.Moves, 0);
        m.SetI16(fleet + Fleet.Army, a);
        int room = m.I16(fleet + Fleet.Ships) * 500;
        m.SetI16(Cell(m.I16(army + Army.X), m.I16(army + Army.Y)), m.I16(army + Army.Cell));
        m.SetI16(army + Army.Cell, -1);
        m.SetI16(army + Army.X, m.I16(fleet + Fleet.X));
        m.SetI16(army + Army.Y, m.I16(fleet + Fleet.Y));
        m.SetI16(army + Army.Moves, 0);
        if (m.U8(Nation.At(m.I16(army + Army.Owner)) + Nation.Human) == 0 && ArmyTroops(a) > room) LeaveBehind(a, room);
    }

    /// <summary>The army aboard a fleet lands, original 0x44B840. For a computer nation, on the nearest free land.</summary>
    public void Disembark(int f, int x, int y)
    {
        if (!CurrentIsHuman) (x, y) = FindNear(x, y, land: true);
        int fleet = Fleet.At(f), a = m.I16(fleet + Fleet.Army), army = Army.At(a);
        m.SetI16(fleet + Fleet.Moves, 0);
        m.SetI16(fleet + Fleet.Army, -1);
        m.SetI16(army + Army.X, x);
        m.SetI16(army + Army.Y, y);
        m.SetI16(army + Army.Cell, m.I16(Cell(x, y)));
        DrawArmy(a);
        m.SetI16(army + Army.Moves, 0);
    }

    /// <summary>
    /// Units beyond a number of troops form a new army beside this one, with a third of its goods, original 0x44F8FC.
    /// </summary>
    private void LeaveBehind(int a, int limit)
    {
        int army = Army.At(a), rest = CreateArmy(m.I16(CurrentNation), m.I16(army + Army.X), m.I16(army + Army.Y));
        int first = -1, troops = 0;
        for (int u = 0; u < Army.UnitCount; u++)
        {
            short unit = m.I16(Army.UnitAt(a, u) + Unit.Troops);
            if (unit <= 0) continue;
            troops += unit;
            if (troops > limit && first == -1) first = u;
        }
        if (first == -1) first = Army.UnitCount - 1;
        while (m.I16(Army.UnitAt(a, first) + Unit.Troops) > 0)
            if (rest > -1) MoveUnit(a, rest, first);
            else RemoveUnit(a, first);

        // Without room for a new army the units are lost, and the goods land in the memory before the first army,
        // which belongs to the city table: an original bug.
        foreach (int goods in (ReadOnlySpan<int>)[Army.Supplies, Army.Money])
        {
            m.SetI16(Army.At(rest) + goods, m.I16(army + goods) / 3);
            Add16(army + goods, -(m.I16(army + goods) / 3));
        }
    }

    /// <summary>
    /// Starts an army without units on free land next to a cell, original 0x449F08. Returns -1 if there is no such land or
    /// there are too many armies.
    /// </summary>
    private int CreateArmy(int owner, int nearX, int nearY)
    {
        (int x, int y) = FreeCellNextTo(nearX, nearY, land: true);
        if (x < 0 || m.I16(ArmyCount) >= 198) return -1;
        int a = m.I16(ArmyCount), army = Army.At(a);
        Add16(ArmyCount, 1);
        m.SetI16(army + Army.X, x);
        m.SetI16(army + Army.Y, y);
        m.SetI16(army + Army.Owner, owner);
        m.SetI16(army + Army.Moves, m.U8(Nation.At(owner) + Nation.Human) == 0 ? 1 : 0);
        m.SetI16(army + Army.Cell, m.I16(Cell(x, y)));
        m.SetI16(army + Army.Supplies, 0);
        m.SetI16(army + Army.Morale, 59);
        m.SetI16(army + Army.Money, 0);
        for (int u = 0; u < Army.UnitCount; u++)
        {
            m.SetI16(Army.UnitAt(a, u) + Unit.Troops, 0);
            m.SetI16(Army.UnitAt(a, u) + Unit.Type, 0);
        }
        m.SetI16(Cell(x, y), owner + MapCode.FirstArmy);
        return a;
    }

    /// <summary>The last cell of free land or open water next to a cell, itself included, or (-1, -1), original 0x4492C0.</summary>
    private (int X, int Y) FreeCellNextTo(int x, int y, bool land)
    {
        (int, int) found = (-1, -1);
        foreach ((int cx, int cy) in CellsAround(x, y))
        {
            short code = m.I16(Cell(cx, cy));
            if (land ? MapCode.IsLand(code) : code is 0 or 1) found = (cx, cy);
        }
        return found;
    }

    /// <summary>Moves one unit to the end of another army, original 0x44ACB4.</summary>
    private void MoveUnit(int from, int to, int u)
    {
        m.Copy(Army.UnitAt(from, u), Army.UnitAt(to, ArmyUnits(to)), Army.UnitBytes);
        if (m.I16(Army.At(from) + Army.Moves) == 0) m.SetI16(Army.At(to) + Army.Moves, 0);
        RemoveUnit(from, u);
        DrawArmy(to);
    }
}
