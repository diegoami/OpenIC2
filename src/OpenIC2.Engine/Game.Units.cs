using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

public sealed partial class Game
{
    /// <summary>Troops in an army, at least 1, original 0x44A698.</summary>
    private int ArmyTroops(int a)
    {
        int troops = 0;
        for (int u = 0; u < Army.UnitCount; u++) troops += m.I16(Army.UnitAt(a, u) + Unit.Troops);
        return troops == 0 ? 1 : troops;
    }

    /// <summary>Slots in use, up to the last unit with troops, original 0x44A66C.</summary>
    private int ArmyUnits(int a)
    {
        int last = -1;
        for (int u = 0; u < Army.UnitCount; u++) if (m.I16(Army.UnitAt(a, u) + Unit.Troops) > 0) last = u;
        return last + 1;
    }

    /// <summary>The first army on a cell, or -1, original 0x449920.</summary>
    private int FindArmy(int x, int y)
    {
        for (int a = 0; a < m.I16(ArmyCount); a++)
            if (m.I16(Army.At(a) + Army.X) == x && m.I16(Army.At(a) + Army.Y) == y && m.I16(Army.At(a) + Army.Owner) > -1) return a;
        return -1;
    }

    /// <summary>The first fleet on a cell, or -1, original 0x449970.</summary>
    private int FindFleet(int x, int y)
    {
        for (int f = 0; f < m.I16(FleetCount); f++)
            if (m.I16(Fleet.At(f) + Fleet.X) == x && m.I16(Fleet.At(f) + Fleet.Y) == y && m.I16(Fleet.At(f) + Fleet.Owner) > -1) return f;
        return -1;
    }

    /// <summary>The last unit takes the place of the one removed, original 0x44AC3C.</summary>
    private void RemoveUnit(int a, int u)
    {
        int last = ArmyUnits(a) - 1;
        m.Copy(Army.UnitAt(a, last), Army.UnitAt(a, u), Army.UnitBytes);
        m.SetI16(Army.UnitAt(a, last) + Unit.Troops, 0);
        if (m.I16(Army.UnitAt(a, 0) + Unit.Troops) == 0) RemoveArmy(a);
        else DrawArmy(a);
    }

    /// <summary>Leaves an army's record without an owner, original 0x44AB90.</summary>
    private void RemoveArmy(int a)
    {
        int army = Army.At(a);
        short x = m.I16(army + Army.X), y = m.I16(army + Army.Y), covered = m.I16(army + Army.Cell);
        if (covered > -1) m.SetI16(Cell(x, y), covered);
        else if (Fixed(Fixes.Cargo))
        {
            for (int f = 0; f < m.I16(FleetCount); f++)
                if (m.I16(Fleet.At(f) + Fleet.Army) == a) m.SetI16(Fleet.At(f) + Fleet.Army, -1);
        }
        // With no fleet there, the original writes just before the first fleet's record, and so does this. With two on one square it may be the wrong one, and the other then
        // carries an army that is gone, or later somebody else's that gets its number.
        else m.SetI16(Fleet.At(FindFleet(x, y)) + Fleet.Army, -1);
        m.SetI16(army + Army.Owner, -1);
    }

    /// <summary>Puts an army's sign for its size and owner on the map, original 0x44A80C.</summary>
    private void DrawArmy(int a)
    {
        int army = Army.At(a);
        int size = (ushort)(ArmyTroops(a) / 1000) switch { < 25 => 200, < 50 => 216, _ => 232 };
        if (m.I16(army + Army.Cell) > -1)
            m.SetI16(Cell(m.I16(army + Army.X), m.I16(army + Army.Y)), m.I16(army + Army.Owner) + size);
    }

    /// <summary>Losses spread over an army; units left too small disband, original 0x44AE20.</summary>
    private void DamageArmy(int a, int percent)
    {
        for (int u = 0; u < Army.UnitCount; u++)
        {
            int divisor = Random(15) + 105, troops = Army.UnitAt(a, u) + Unit.Troops;
            Add16(troops, -(m.I16(troops) / divisor * percent));
        }
        for (int u = Army.UnitCount - 1; u >= 0; u--)
        {
            int unit = Army.UnitAt(a, u);
            short troops = m.I16(unit + Unit.Troops), label = m.I16(unit + Unit.Label);
            if (troops <= 0 || label < 0) continue;
            int standard = m.I16(UnitType.At(m.I16(unit + Unit.Type)) + UnitType.StandardSize);
            // Regulars disband below a tenth of the standard size, and mercenaries below a fifth.
            if (standard / (label == 0 ? 10 : 5) > troops) RemoveUnit(a, u);
        }
    }

    /// <summary>Damage to a fleet and the army aboard, from the odds of a fight or a storm, original 0x44B4F8.</summary>
    private void DamageFleet(int f, int against, int strength)
    {
        int fleet = Fleet.At(f);
        short ratio = (short)Math.Max((short)1, (short)(against * 100 / Divisor(strength)));
        short damage = (short)(ratio * ratio / 100);
        Add16(fleet + Fleet.Ships, -(m.I16(fleet + Fleet.Ships) * damage / 300));
        Add16(fleet + Fleet.Condition, -(m.I16(fleet + Fleet.Condition) * damage / 300));

        short Aboard() => m.I16(fleet + Fleet.Army);
        if (Aboard() > -1) DamageArmy(Aboard(), damage);
        if (Aboard() > -1 && damage > 70)
        {
            short lost = (short)((short)ArmyUnits(Aboard()) * damage / 250);
            for (int i = 0; i <= lost && (Aboard() > -1 || !Fixed(Fixes.Cargo)); i++) RemoveUnit(Aboard(), Random(ArmyUnits(Aboard())));
        }
        DrawFleet(f);
    }

    /// <summary>Leaves a fleet's record without an owner; an army aboard is lost with it, original 0x44AD38.</summary>
    private void RemoveFleet(int f)
    {
        int fleet = Fleet.At(f);
        if (m.I16(fleet + Fleet.Countdown) == -1) m.SetI16(Cell(m.I16(fleet + Fleet.X), m.I16(fleet + Fleet.Y)), 0);
        if (m.I16(fleet + Fleet.Army) > -1) RemoveArmy(m.I16(fleet + Fleet.Army));
        m.SetI16(fleet + Fleet.Owner, -1);
    }

    /// <summary>Puts a fleet's sign for its size and owner on the map, original 0x44A878.</summary>
    private void DrawFleet(int f)
    {
        int fleet = Fleet.At(f);
        int size = m.U16(fleet + Fleet.Ships) switch { < 25 => 300, < 50 => 316, _ => 332 };
        m.SetI16(Cell(m.I16(fleet + Fleet.X), m.I16(fleet + Fleet.Y)), m.I16(fleet + Fleet.Owner) + size);
    }

    /// <summary>A finished fleet puts to sea near its city, original 0x44A050.</summary>
    private void LaunchFleet(int f)
    {
        int fleet = Fleet.At(f), city = m.I16(fleet + Fleet.Condition);
        AddNews(NationName(m.I16(fleet + Fleet.Owner)), Text(" finishes a new fleet at "), CityName(city), Text("."));
        (int x, int y) = FindSeaNear(m.I16(City.At(city) + City.X), m.I16(City.At(city) + City.Y));
        m.SetI16(fleet + Fleet.X, x);
        m.SetI16(fleet + Fleet.Y, y);
        m.SetI16(fleet + Fleet.Condition, 100);
        m.SetI16(fleet + Fleet.Countdown, -1);
        m.SetI16(fleet + Fleet.Army, -1);
        m.SetI16(fleet + Fleet.Supplies, 50);
        m.SetI16(fleet + Fleet.Money, 0);
        m.SetI16(fleet + Fleet.Cell, 0);
        DrawFleet(f);
    }

    private (int X, int Y) FindSeaNear(int x, int y) => FindNear(x, y, land: false);

    /// <summary>
    /// Free land or open water in the smallest square around a cell that has any, the last such cell, original 0x44939C.
    /// </summary>
    private (int X, int Y) FindNear(int x, int y, bool land)
    {
        for (int distance = 0; distance < MapWidth; distance++)
        {
            (int X, int Y) found = (-1, -1);
            for (int dx = -distance; dx <= distance; dx++)
                for (int dy = -distance; dy <= distance; dy++)
                {
                    (int cx, int cy) = Clamp(x + dx, y + dy);
                    short code = m.I16(Cell(cx, cy));
                    if (land ? MapCode.IsLand(code) : code is 0 or 1 && !IsClosedSea(cx, cy)) found = (cx, cy);
                }
            if (found.X > -1) return found;
        }
        // The original would search for ever.
        throw new InvalidDataException("The map has no such place.");
    }

    /// <summary>Waters in the east and south-east where no fleet is launched, original 0x4496BC.</summary>
    private static bool IsClosedSea(int x, int y) => x > 247 || (x > 213 && y > 98);
}
