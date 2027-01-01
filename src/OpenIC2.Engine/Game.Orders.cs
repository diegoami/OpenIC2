using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

/// <summary>What the player has picked on the unit map. The original keeps this in the window itself.</summary>
public sealed class MapSelection
{
    public int X = -1, Y = -1;
    public int Code;
    public int City = -1, Army = -1, Fleet = -1;
}

/// <summary>
/// Orders given on the unit map, with the checks and questions of the original's window. The current nation is the
/// player's. Buttons and drawing are left to the caller.
/// </summary>
public sealed partial class Game
{
    /// <summary>
    /// A click on a map cell, original 0x446420. What the information window shows is left to the caller. A click with the
    /// right button first drops a selected army or fleet, unless one of the player's own is clicked.
    /// </summary>
    public void ClickOnMap(MapSelection s, int x, int y, bool rightButton)
    {
        short code = m.I16(Cell(x, y)), current = m.I16(CurrentNation);
        if (code is < MapCode.FirstCity or > MapCode.LastFleet)
        {
            MoveOnMap(s, x, y);
            return;
        }
        if (rightButton)
        {
            if ((code - MapCode.FirstArmy) % 16 != current) m.SetI16(SelectedArmy, -1);
            if ((code - MapCode.FirstFleet) % 16 != current) m.SetI16(SelectedFleet, -1);
        }
        SelectOnMap(s, x, y);
    }

    /// <summary>
    /// The player clicks a unit or a city: attack it, go aboard it, or select it. Original 0x4466CC.
    /// </summary>
    private void SelectOnMap(MapSelection s, int x, int y)
    {
        short army = m.I16(SelectedArmy);
        bool armyReady = army >= 0 && m.I16(Army.At(army) + Army.Moves) >= 1 && NextTo(Army.At(army), x, y);
        short current = m.I16(CurrentNation), code = m.I16(Cell(x, y));
        (s.X, s.Y, s.Code) = (x, y, code);

        if (MapCode.IsCity(code))
        {
            (s.City, s.Army, s.Fleet) = (FindCity(x, y), -1, -1);
            short owner = m.I16(City.At(s.City) + City.Owner);
            if (armyReady && owner != current && DeclareWar(owner, "Are you sure you want to attack this city ?"))
            {
                AttackCity(army, s.City);
                ClearSelection(s);
            }
            m.SetI16(SelectedArmy, -1);
            m.SetI16(SelectedFleet, -1);
        }
        else if (MapCode.IsArmy(code))
        {
            (s.City, s.Army, s.Fleet) = (-1, FindArmy(x, y), -1);
            short owner = m.I16(Army.At(s.Army) + Army.Owner);
            if (owner == current)
            {
                m.SetI16(SelectedArmy, s.Army);
                return;
            }
            if (armyReady && DeclareWar(owner, "Are you sure you want to attack this army ?"))
            {
                AttackArmy(army, s.Army);
                ClearSelection(s);
            }
            m.SetI16(SelectedArmy, -1);
            m.SetI16(SelectedFleet, -1);
        }
        else if (MapCode.IsFleet(code))
        {
            (s.City, s.Army, s.Fleet) = (-1, -1, FindFleet(x, y));
            int fleet = Fleet.At(s.Fleet);
            short owner = m.I16(fleet + Fleet.Owner);
            if (owner == current)
            {
                m.SetI16(SelectedFleet, s.Fleet);
                if (armyReady && m.I16(fleet + Fleet.Army) == -1)
                {
                    if (ArmyTroops(army) / 500 > m.I16(fleet + Fleet.Ships)) events.Refuse("The army is too large for this fleet ?");
                    else Embark(army, s.Fleet);
                }
                m.SetI16(SelectedArmy, -1);
                return;
            }
            short attacker = m.I16(SelectedFleet);
            if (attacker < 0 || m.I16(Fleet.At(attacker) + Fleet.Moves) < 1 || !NextTo(Fleet.At(attacker), x, y))
            {
                m.SetI16(SelectedArmy, -1);
                m.SetI16(SelectedFleet, -1);
            }
            else if (CityOfNationNextTo(owner, x, y) >= 0) events.Refuse("You cannot attack a fleet docked at its own city !");
            else if (DeclareWar(owner, "Are you sure you want to attack this fleet ?"))
            {
                AttackFleet(attacker, s.Fleet);
                ClearSelection(s);
            }
        }
    }

    /// <summary>The player sends the selected army or fleet to a cell, original 0x446CA4.</summary>
    private void MoveOnMap(MapSelection s, int x, int y)
    {
        short code = m.I16(Cell(x, y)), current = m.I16(CurrentNation);
        if (s.Army > -1 && m.I16(Army.At(s.Army) + Army.Owner) == current && code >= MapCode.FirstLand)
            MoveTwice(s, Army.At(s.Army), Army.Moves, x, y, () => MoveArmy(s.Army, x, y));
        if (s.Fleet < 0 || m.I16(Fleet.At(s.Fleet) + Fleet.Owner) != current) return;
        int fleet = Fleet.At(s.Fleet);
        if (code < MapCode.FirstLand) MoveTwice(s, fleet, Fleet.Moves, x, y, () => MoveFleet(s.Fleet, x, y));
        else if (code <= MapCode.LastLand && NextTo(fleet, x, y) && m.I16(fleet + Fleet.Army) > -1)
        {
            Disembark(s.Fleet, x, y);
            ClearSelection(s);
        }
    }

    /// <summary>Original 0x446D9C for armies, original 0x446E24 for fleets: a second try goes on from where the first one stopped.</summary>
    private void MoveTwice(MapSelection s, int unit, int moves, int x, int y, Action move)
    {
        move();
        if ((m.I16(unit) != x || m.I16(unit + 2) != y) && m.I16(unit + moves) > 0) move();
        (s.X, s.Y) = (m.I16(unit), m.I16(unit + 2));
        if (m.I16(unit + moves) == 0) ClearSelection(s);
    }

    /// <summary>The selected army takes in one of its own next to it, original 0x4472FC.</summary>
    public void JoinArmies(MapSelection s)
    {
        int a = s.Fleet < 0 ? s.Army : m.I16(Fleet.At(s.Fleet) + Fleet.Army);
        if (a < 0 || m.I16(Army.At(a) + Army.Owner) != m.I16(CurrentNation)) return;
        int other = OwnArmyNextTo(a);
        if (other < 0) return;
        int army = Army.At(a), joining = Army.At(other);
        if (m.I16(joining + Army.Cell) == -1 || m.I16(army + Army.Cell) == -1)
            events.Refuse("An army on a fleet cannot be combined with another.");
        else if (ArmyUnits(a) + ArmyUnits(other) > Army.UnitCount) events.Refuse("These 2 armies combined contain more than 20 units.");
        else if (ArmyTroops(a) + ArmyTroops(other) > 100000)
            events.Refuse("These 2 armies combined contain more than 100,000 troops.");
        else
        {
            while (m.I16(Army.UnitAt(other, 0) + Unit.Troops) > 0) MoveUnit(other, a, 0);
            TakeGoods(army, joining);
            RemoveArmy(other);
            m.SetI16(army + Army.Moves, 0);
            s.Code = m.I16(Cell(m.I16(army + Army.X), m.I16(army + Army.Y)));
        }
    }

    /// <summary>The selected fleet takes in one of its own next to it, original 0x447A48.</summary>
    public void JoinFleets(MapSelection s)
    {
        if (s.Fleet < 0 || m.I16(Fleet.At(s.Fleet) + Fleet.Owner) != m.I16(CurrentNation)) return;
        int other = OwnFleetNextTo(s.Fleet);
        if (other < 0) return;
        int fleet = Fleet.At(s.Fleet), joining = Fleet.At(other);
        if (m.I16(fleet + Fleet.Ships) + m.I16(joining + Fleet.Ships) > 100)
            events.Refuse("There are more than 100 ships in these fleets combined.");
        else if (m.I16(joining + Fleet.Army) >= 0 || m.I16(fleet + Fleet.Army) >= 0)
            events.Refuse("You cannot join fleets if one is carrying an army.");
        else
        {
            foreach (int field in (ReadOnlySpan<int>)[Fleet.Ships, Fleet.Supplies, Fleet.Money]) Add16(fleet + field, m.I16(joining + field));
            m.SetI16(fleet + Fleet.Moves, 0);
            RemoveFleet(other);
            DrawFleet(s.Fleet);
            s.Code = m.I16(Cell(m.I16(fleet + Fleet.X), m.I16(fleet + Fleet.Y)));
        }
    }

    /// <summary>The selected army goes home; its goods stay in a city of its own next to it, original 0x4476AC.</summary>
    public void DisbandArmy(MapSelection s)
    {
        if (s.Army < 0 || m.I16(Army.At(s.Army) + Army.Owner) != m.I16(CurrentNation)) return;
        int army = Army.At(s.Army);
        int city = CityOfNationNextTo(m.I16(CurrentNation), m.I16(army + Army.X), m.I16(army + Army.Y));
        if (city == -1)
        {
            events.Refuse("An army must be near its own city to disband.");
            return;
        }
        if (!events.Confirm("Are you sure you want to disband this army ?")) return;
        Add32(CurrentNationRecord + Nation.Treasury, m.I16(army + Army.Money));
        Add16(City.At(city) + City.Supplies, m.I16(army + Army.Supplies));
        RemoveArmy(s.Army);
        ClearSelection(s);
    }

    /// <summary>The selected fleet is given up near a city of its own, original 0x447E34.</summary>
    public void ScuttleFleet(MapSelection s)
    {
        if (s.Fleet < 0 || m.I16(Fleet.At(s.Fleet) + Fleet.Owner) != m.I16(CurrentNation)) return;
        int fleet = Fleet.At(s.Fleet);
        if (m.I16(fleet + Fleet.Army) >= 0)
        {
            events.Refuse("A fleet cannot be scuttled while it is carrying an army.");
            return;
        }
        int city = CityOfNationNextTo(m.I16(CurrentNation), m.I16(fleet + Fleet.X), m.I16(fleet + Fleet.Y));
        if (city == -1)
        {
            events.Refuse("To scuttle a fleet it must be near one of your cities.");
            return;
        }
        if (!events.Confirm("Are you sure you want to scuttle this fleet ?")) return;
        events.PlaySound(8);
        Add32(CurrentNationRecord + Nation.Treasury, m.I16(fleet + Fleet.Money));
        Add16(City.At(city) + City.Supplies, m.I16(fleet + Fleet.Supplies));
        RemoveFleet(s.Fleet);
        ClearSelection(s);
    }

    /// <summary>Nothing is selected any more, original 0x446EAC. The original clears only the first coordinate.</summary>
    private void ClearSelection(MapSelection s)
    {
        s.City = s.Army = s.Fleet = s.X = -1;
        m.SetI16(SelectedArmy, -1);
        m.SetI16(SelectedFleet, -1);
    }

    /// <summary>An attack needs a war; without one the player is asked and the war begins.</summary>
    private bool DeclareWar(int nation, string question)
    {
        if (JointAllies(m.I16(CurrentNation), nation))
        {
            events.Refuse("You cannot attack your joint ally.");
            return false;
        }
        if (AtWarWithCurrent(nation)) return true;
        if (!events.Confirm(question)) return false;
        SetRelation(m.I16(CurrentNation), nation, Relation.War);
        return true;
    }

    /// <summary>Whether a cell touches a unit's own, original 0x4492A0.</summary>
    private bool NextTo(int unit, int x, int y) => Math.Max(Math.Abs(m.I16(unit) - x), Math.Abs(m.I16(unit + 2) - y)) == 1;

    /// <summary>The last army of the same owner next to an army, or -1, original 0x449D64.</summary>
    private int OwnArmyNextTo(int a)
    {
        int found = -1, army = Army.At(a);
        for (int i = 0; i < m.I16(ArmyCount); i++)
            if (i != a && m.I16(Army.At(i) + Army.Owner) == m.I16(army + Army.Owner)
                && NextTo(army, m.I16(Army.At(i) + Army.X), m.I16(Army.At(i) + Army.Y))) found = i;
        return found;
    }

    /// <summary>The last launched fleet of the same owner next to a fleet, or -1, original 0x449DD8.</summary>
    private int OwnFleetNextTo(int f)
    {
        int found = -1, fleet = Fleet.At(f);
        for (int i = 0; i < m.I16(FleetCount); i++)
            if (i != f && m.I16(Fleet.At(i) + Fleet.Owner) == m.I16(fleet + Fleet.Owner) && m.I16(Fleet.At(i) + Fleet.Countdown) == -1
                && NextTo(fleet, m.I16(Fleet.At(i) + Fleet.X), m.I16(Fleet.At(i) + Fleet.Y))) found = i;
        return found;
    }
}
