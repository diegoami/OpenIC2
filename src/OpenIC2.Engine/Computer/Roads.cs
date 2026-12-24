using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

/// <summary>How the computer finds its way on the map.</summary>
public sealed partial class Game
{
    private const int JunctionCount = 59;

    private (int X, int Y) PlaceAt(int address) => (m.I16(address), m.I16(address + 2));

    private (int X, int Y) ArmyPlace(int a) => PlaceAt(Army.At(a));

    private (int X, int Y) FleetPlace(int f) => PlaceAt(Fleet.At(f));

    private (int X, int Y) CityPlace(int c) => PlaceAt(City.At(c) + City.X);

    private (int X, int Y) Junction(int j) => PlaceAt(Junctions + j * 4);

    private static int Distance((int X, int Y) a, (int X, int Y) b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    private short CodeAt((int X, int Y) at) => m.I16(Cell(at.X, at.Y));

    /// <summary>Open sea, a storm or a fleet; anything else counts as land.</summary>
    private bool IsWater((int X, int Y) at) => CodeAt(at) is < 2 or >= MapCode.FirstFleet;

    /// <summary>
    /// The squares of the straight line between two places, as units walk it, without the first. It does not stop at the second.
    /// </summary>
    private static IEnumerable<(int X, int Y)> StraightLine((int X, int Y) from, (int X, int Y) to)
    {
        int dx = Math.Abs(to.X - from.X), dy = Math.Abs(to.Y - from.Y), stepX = Math.Sign(to.X - from.X), stepY = Math.Sign(to.Y - from.Y);
        bool steep = dy > dx;
        if (steep) (dx, dy) = (dy, dx);
        // Here the original would never end.
        if (dx == 0) throw new InvalidDataException("There is no line from a place to itself.");
        (int x, int y) = from;
        for (int error = dy * 2 - dx; ; error += dy * 2)
        {
            for (; error >= 0; error -= dx * 2) (x, y) = steep ? (x + stepX, y) : (x, y + stepY);
            (x, y) = steep ? (x, y + stepY) : (x + stepX, y);
            yield return (x, y);
        }
    }

    /// <summary>
    /// The straight way leads over land only, or over water only; the last square may be either. Original 0x44CB40. For a
    /// way to where one already is, the original answers from whatever its stack holds; for the ways from land and those to
    /// junctions that is always yes.
    /// </summary>
    private bool IsStraightWay((int X, int Y) from, (int X, int Y) to, bool fromHere = true)
    {
        int length = Distance(from, to);
        if (length == 0) return fromHere;
        bool water = IsWater(from);
        return StraightLine(from, to).Take(length - 1).All(at => IsWater(at) == water);
    }

    /// <summary>
    /// Follows the straight way from one place towards another until land turns into water or the other way round,
    /// original 0x44CD08. Gives the last square before that, if any, and the first behind. Closed seas count as land for those on land.
    /// </summary>
    private ((int X, int Y)? Shore, (int X, int Y) Beyond) FindShore((int X, int Y) from, (int X, int Y) to)
    {
        bool water = IsWater(from);
        (int X, int Y)? last = null;
        foreach ((int X, int Y) at in StraightLine(from, to))
        {
            if (IsWater(at) != water && (water || !IsClosedSea(at.X, at.Y))) return (last, at);
            last = at;
        }
        throw new InvalidDataException("A line without an end.");
    }

    /// <summary>
    /// The last direction with three squares of the same kind ahead, and the third of them, original 0x44CEC8. While the
    /// computer's fleets move, any water will do.
    /// </summary>
    private (int X, int Y)? FindOpenStretch((int X, int Y) from)
    {
        (int X, int Y)? found = null;
        bool water = IsWater(from);
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                if (Enumerable.Range(1, 3).All(i => IsWater(Ahead(i)) == water || (IsWater(Ahead(i)) && (m.U8(FleetsMove) & 1) != 0))) found = Ahead(3);
                (int X, int Y) Ahead(int i) => Clamp(from.X + dx * i, from.Y + dy * i);
            }
        return found;
    }

    /// <summary>
    /// Which island a place is on, or -1, and whether it is in the south or the east. Original 0x44CA30 and original 0x44EB18,
    /// and the beginning of original 0x44DA88.
    /// </summary>
    private (int Island, bool South) RegionOf((int X, int Y) at)
    {
        int island = -1;
        bool south = true;
        for (int i = 0; i < 8; i++)
        {
            int r = Islands + i * 8;
            if (m.I16(r) < at.X && at.X < m.I16(r + 2) && m.I16(r + 4) < at.Y && at.Y < m.I16(r + 6)) island = i;
        }
        for (int i = 0; i < 6; i++)
            if (at.X < m.I16(NorthernShores + i * 4) && at.Y < m.I16(NorthernShores + i * 4 + 2)) south = false;
        return (island, south);
    }

    /// <summary>Two places are not connected by land, original 0x44EB9C.</summary>
    private bool IsOverseas((int X, int Y) a, (int X, int Y) b) => RegionOf(a) != RegionOf(b);

    /// <summary>An army can get to a place: its nation has a fleet, or it can walk. Original 0x44CAB4.</summary>
    private bool CanReach(int a, (int X, int Y) to)
    {
        for (int f = 0; f < m.I16(FleetCount); f++)
            if (m.I16(Fleet.At(f) + Fleet.Owner) == m.I16(Army.At(a) + Army.Owner)) return true;
        return !IsOverseas(ArmyPlace(a), to);
    }

    /// <summary>
    /// The next junction on the way to a place, original 0x44D174. The regions are 0 for the sea, 1 for the south and east,
    /// 2 for the north-west and 3 for the islands.
    /// </summary>
    /// <remarks>
    /// If no junction is in sight of the goal, it looks for a way to a place near the goal instead, and so on. Two such places
    /// can lead to each other. The original then goes on until its stack is full and crashes; the port finds no way.
    /// </remarks>
    private (int X, int Y)? FindJunction(int region, (int X, int Y) from, (int X, int Y) to, int attempts = 1000)
    {
        if (attempts == 0) return null;
        (int first, int last, int hub) = region switch { 0 => (1, 25, 9), 1 => (26, 39, 32), 2 => (40, 54, 43), _ => (55, 58, -1) };
        List<int> near = [];
        int common = -1, commonDistance = 1000, goal = -1, goalDistance = 1000;
        for (int j = first; j <= last; j++)
        {
            int distance = Distance(from, Junction(j));
            bool reachable = distance > 0 && IsStraightWay(from, Junction(j));
            if (reachable) near.Add(j);
            if (distance == 0 || !IsStraightWay(to, Junction(j))) continue;
            if (distance < goalDistance) (goal, goalDistance) = (j, distance);
            if (reachable && distance < commonDistance) (common, commonDistance) = (j, distance);
        }
        if (common > -1) return Junction(common);
        if (near.Count == 0) return FindOpenStretch(from);
        if (goal > -1) return Junction(FollowRoads(region, near, goal, hub));
        (int X, int Y)? around = FindOpenStretch(to);
        return around is { } stretch && !IsStraightWay(from, stretch) ? FindJunction(region, from, stretch, attempts - 1) : around;
    }

    /// <summary>
    /// Of the junctions in sight, the one closest to the goal on a road that has both, or else the one closest to the
    /// region's hub, original 0x44D010.
    /// </summary>
    private int FollowRoads(int region, List<int> near, int goal, int hub)
    {
        int toGoal = -1, goalDistance = 1000, toHub = -1, hubDistance = 1000, hubAt = -1;
        foreach (int j in near)
            for (int road = 0; road < 7; road++)
            {
                int at = -1, goalAt = -1;
                for (int i = 0; i < 8; i++)
                {
                    int junction = m.I16(Roads + region * 0x70 + road * 16 + i * 2);
                    if (junction == j) at = i;
                    if (junction == goal) goalAt = i;
                    if (junction == hub) hubAt = i;     // on a road without the hub the original keeps the last one's place
                }
                if (at < 0) continue;
                if (goalAt > -1 && Math.Abs(at - goalAt) < goalDistance) (toGoal, goalDistance) = (j, Math.Abs(at - goalAt));
                if (Math.Abs(at - hubAt) < hubDistance) (toHub, hubDistance) = (j, Math.Abs(at - hubAt));
            }
        return toGoal > -1 ? toGoal : toHub;
    }

    /// <summary>
    /// Sends an army to a place, over land by the roads or to the nearest fleet and across the sea, original 0x44DBA8 with
    /// original 0x44DB38.
    /// </summary>
    /// <param name="oldWay">
    /// The original looks at its variable for the next stop on the way even if it went straight and never set it. It then finds
    /// what an earlier call left there: a stop, except after <see cref="GoHome"/> has followed <see cref="GoToMercenaries"/>.
    /// </param>
    /// <returns>Whether that variable holds a stop at the end.</returns>
    private bool March(int a, (int X, int Y) to, bool oldWay = true)
    {
        int army = Army.At(a);
        short moves = m.I16(army + Army.Moves);
        if (m.I16(army + Army.Cell) == -1)
        {
            // Aboard: the fleet is to go to the shore in front of the place.
            int f = FindFleet(m.I16(army + Army.X), m.I16(army + Army.Y));
            SetRoute(f, FindShore(to, FleetPlace(f)).Shore);
            Add16(army + Army.Moves, -2);
            return oldWay;
        }

        (int X, int Y)? way = null;
        bool hasWay = oldWay;
        if (IsStraightWay(ArmyPlace(a), to)) MoveArmy(a, to.X, to.Y);
        else
        {
            (int island, bool south) = RegionOf(to);
            if (RegionOf(ArmyPlace(a)) == (island, south))
                way = FindJunction(island > -1 ? 3 : south ? 1 : 2, ArmyPlace(a), to);
            else way = GoToFleet();
            hasWay = way is not null;
            if (way is { } next) MoveArmy(a, next.X, next.Y);
        }
        if (moves == m.I16(army + Army.Moves) && moves > 0 && hasWay)
        {
            way = FindOpenStretch(ArmyPlace(a));
            hasWay = way is not null;
            if (way is { } next) MoveArmy(a, next.X, next.Y);
            Add16(army + Army.Moves, -1);
        }
        if (Distance(ArmyPlace(a), to) > 1 && m.I16(army + Army.Moves) > 0 && hasWay) March(a, to);
        return hasWay;

        // Goes aboard the nearest fleet, or to the shore in front of it. Original 0x44D9A8.
        (int X, int Y)? GoToFleet()
        {
            int nearest = -1, distance = 1000;
            for (int f = 0; f < m.I16(FleetCount); f++)
            {
                int fleet = Fleet.At(f);
                if (m.I16(fleet + Fleet.Owner) != m.I16(CurrentNation) || m.I16(fleet + Fleet.Army) != -1 || m.I16(fleet + Fleet.Countdown) != -1
                    || m.I16(fleet + Fleet.Moves) <= 0 || Distance(ArmyPlace(a), FleetPlace(f)) >= distance) continue;
                (nearest, distance) = (f, Distance(ArmyPlace(a), FleetPlace(f)));
            }
            if (nearest < 0) return null;
            if (distance == 1)
            {
                Embark(a, nearest);
                return null;
            }
            ((int X, int Y)? shore, (int X, int Y) beyond) = FindShore(ArmyPlace(a), FleetPlace(nearest));
            SetRoute(nearest, beyond);
            // From now on the army is on its way to the shore.
            if (shore is { } at) to = at;
            return shore;
        }
    }

    private void SetRoute(int f, (int X, int Y)? to)
    {
        m.SetI16(Fleet.At(f) + Fleet.RouteX, to?.X ?? -1);
        m.SetI16(Fleet.At(f) + Fleet.RouteX + 2, to?.Y ?? -1);      // the original leaves what its stack held if there is no place
    }

    /// <summary>
    /// Sends a fleet to a place, original 0x44E1FC. There it lands the army aboard, takes supplies, or attacks.
    /// </summary>
    /// <param name="fromHere">
    /// What to make of a way to where the fleet already is, see <see cref="IsStraightWay"/>. The original finds the distance to the
    /// last enemy fleet it has looked at, or nothing if that one was in port or the fleet is on its route.
    /// </param>
    private void Sail(int f, (int X, int Y) to, bool fromHere = true)
    {
        int fleet = Fleet.At(f);
        short code = CodeAt(to), moves = m.I16(fleet + Fleet.Moves);
        (int X, int Y)? way = to;
        if (IsStraightWay(FleetPlace(f), to, fromHere)) MoveFleet(f, to.X, to.Y);
        else
        {
            (int X, int Y) goal = code is >= 2 and <= 247 ? FindSeaNear(to.X, to.Y) : to;
            way = FindJunction(0, FleetPlace(f), goal);
            if (way is { } next) MoveFleet(f, next.X, next.Y);
        }
        if (moves == m.I16(fleet + Fleet.Moves) && moves > 0 && way is not null)
        {
            way = FindOpenStretch(FleetPlace(f));
            if (way is { } next) MoveFleet(f, next.X, next.Y);
            Add16(fleet + Fleet.Moves, -1);
        }
        if (Distance(FleetPlace(f), to) > 1 && m.I16(fleet + Fleet.Moves) > 0 && way is not null && to.X > -1) Sail(f, to);

        if (Distance(to, FleetPlace(f)) != 1 || m.I16(fleet + Fleet.Moves) <= 0) return;
        if ((ushort)code < 2)
        {
            if (MoveCost(code) < m.I16(fleet + Fleet.Moves)) MoveFleet(f, to.X, to.Y);
        }
        else if (MapCode.IsLand(code))
        {
            if (m.I16(fleet + Fleet.Army) > -1) Disembark(f, to.X, to.Y);
        }
        else if (MapCode.IsCity(code))
        {
            int c = FindCity(to.X, to.Y);
            if (!AtWarWithCurrent(m.I16(City.At(c) + City.Owner))) SupplyFleetFromCity(c, f);
        }
        else if (MapCode.IsFleet(code))
        {
            int other = FindFleet(to.X, to.Y);
            if (other > -1 && m.I16(Nation.At(m.I16(fleet + Fleet.Owner)) + Nation.Relations + m.I16(Fleet.At(other) + Fleet.Owner) * 2) == Relation.War)
                AttackFleet(f, other);
        }
    }

    /// <summary>
    /// A computer nation's fleet takes supplies from a city, original 0x44F7E4. At its own cities it also gets money and is
    /// repaired at once, whatever that does to the treasury.
    /// </summary>
    private void SupplyFleetFromCity(int c, int f)
    {
        int city = City.At(c), fleet = Fleet.At(f), treasury = CurrentNationRecord + Nation.Treasury;
        short amount = Math.Min((short)(m.I16(fleet + Fleet.Ships) * 8 - m.I16(fleet + Fleet.Supplies)), m.I16(city + City.Supplies));
        if (m.I16(city + City.Owner) == m.I16(fleet + Fleet.Owner))
        {
            if (m.I16(fleet + Fleet.Money) < 100 && m.I32(treasury) > 100)
            {
                Add16(fleet + Fleet.Money, 100);
                Add32(treasury, -100);
            }
            short condition = m.I16(fleet + Fleet.Condition);
            if (condition < 95 && !(Fixed(Fixes.Spending) && (100 - condition) * m.I16(fleet + Fleet.Ships) / 5 > m.I32(treasury)))
            {
                Add32(treasury, -((100 - condition) * m.I16(fleet + Fleet.Ships) / 5));
                m.SetI16(fleet + Fleet.Condition, 100);
            }
        }
        else
        {
            amount = Math.Min(amount, (short)(m.I16(fleet + Fleet.Money) / 5));
            int price = amount / 5;
            Add16(fleet + Fleet.Money, -price);
            Add32(Nation.At(m.I16(city + City.Owner)) + Nation.Treasury, price);
        }
        Add16(fleet + Fleet.Supplies, amount);
        Add16(city + City.Supplies, -amount);
    }
}
