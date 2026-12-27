using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

/// <summary>What the computer does with a nation's armies and fleets.</summary>
public sealed partial class Game
{
    private const int Worthwhile = 100;     // how good a target must be; strength against its strength, in percent, less the way

    /// <summary>Original 0x44F31C.</summary>
    private void MoveComputerArmies()
    {
        m.SetU8(FleetsMove, 0);
        DefendCapital();
        int count = m.I16(ArmyCount);
        for (int a = 0; a < count; a++)
        {
            if (m.U8(InBattle) != 0) continue;
            int army = Army.At(a);
            if (m.I16(army + Army.Owner) == m.I16(CurrentNation)) SupplyComputerArmy(a);
            if (m.I16(army + Army.Owner) != m.I16(CurrentNation) || m.I16(army + Army.Moves) <= 0) continue;

            int depot = FindSupplies(a);
            (int city, short cityValue, short cityDistance) = FindCityToAttack(a);
            (int enemy, short enemyValue, short enemyDistance) = FindArmyToAttack(a);
            short moves = m.I16(army + Army.Moves), supplies = m.I16(army + Army.Supplies);
            bool wayLeft = true;
            if (enemyValue > Worthwhile && (supplies > 0 || m.I16(army + Army.Morale) > 59 || enemyDistance < 9)
                && (cityValue <= Worthwhile || cityDistance >= moves || enemyDistance <= moves * 2)) March(a, ArmyPlace(enemy));
            else if (cityValue > Worthwhile && (supplies > 0 || cityDistance < 20)) March(a, CityPlace(city));
            else if (ArmyTroops(a) / 500 >= supplies || city == -1) March(a, CityPlace(depot));
            else
            {
                wayLeft = GoToMercenaries(a);
                if (enemyValue > 70 || cityValue > 85)
                {
                    March(a, enemyValue > 70 ? ArmyPlace(enemy) : CityPlace(city));
                    wayLeft = true;
                }
            }
            if (!HasMoved(a)) GoHome(a, wayLeft || Fixed(Fixes.Leftovers));
        }
    }

    /// <summary>
    /// If foreign armies are close to the capital, a few armies turn back against them, original 0x44EFC8. It looks at nine of
    /// them at most.
    /// </summary>
    private void DefendCapital()
    {
        (int X, int Y) capital = CityPlace(m.I16(CurrentNationRecord + Nation.Capital));
        List<int> threats = [];
        int count = m.I16(ArmyCount);
        for (int a = 0; a < count; a++)
        {
            int owner = m.I16(Army.At(a) + Army.Owner);
            if (owner < 0 || owner == m.I16(CurrentNation) || IsOverseas(ArmyPlace(a), capital)) continue;
            int distance = Distance(ArmyPlace(a), capital);
            bool war = m.I16(Nation.At(owner) + Nation.Relations + m.I16(CurrentNation) * 2) == Relation.War;
            if (distance >= (war ? 20 : 10)) continue;
            if (threats.Count < 9) threats.Add(a);
        }
        if (threats.Count == 0) return;
        int sent = 0;
        for (int a = 0; a < count; a++)
        {
            int army = Army.At(a);
            short moves = m.I16(army + Army.Moves);
            if (m.I16(army + Army.Owner) != m.I16(CurrentNation) || moves <= 0 || sent >= threats.Count + 2) continue;
            int fromHome = Distance(ArmyPlace(a), capital);
            (_, short enemyValue, short enemyDistance) = FindArmyToAttack(a);
            (_, short cityValue, short cityDistance) = FindCityToAttack(a);
            // Armies far from home that have something better to do right now go on.
            if (fromHome > moves * 3 && ((enemyValue > Worthwhile && moves > enemyDistance) || (cityValue > Worthwhile && moves > cityDistance))) continue;

            int nearest = -1, distance = 1000;
            foreach (int threat in threats)
            {
                int owner = m.I16(Army.At(threat) + Army.Owner);
                if (owner < 0 || Distance(ArmyPlace(a), ArmyPlace(threat)) >= distance || (!AtWarWithCurrent(owner) && fromHome < 20)) continue;
                (nearest, distance) = (threat, Distance(ArmyPlace(a), ArmyPlace(threat)));
            }
            if (nearest < 0) continue;
            sent++;
            bool chase = m.I16(Army.At(nearest) + Army.Cell) != -1 && AtWarWithCurrent(m.I16(Army.At(nearest) + Army.Owner));
            March(a, chase ? ArmyPlace(nearest) : capital);
        }
    }

    /// <summary>
    /// Supplies from every city up to four squares away, and all mercenaries there during a war, original 0x44E41C. Unlike a
    /// player's, they are not even asked whether they can be paid.
    /// </summary>
    private void SupplyComputerArmy(int a)
    {
        int army = Army.At(a), units = ArmyUnits(a);
        short money = m.I16(army + Army.Money);
        bool war = IsAtWar(m.I16(CurrentNation));
        for (int c = 0; c < City.Count; c++)
        {
            int city = City.At(c);
            if (Distance(CityPlace(c), ArmyPlace(a)) > 4) continue;
            bool own = m.I16(city + City.Owner) == m.I16(CurrentNation), enemy = AtWarWithCurrent(m.I16(city + City.Owner));
            if (m.I16(city + City.Supplies) > 0 && (own || (!enemy && money > 0))) SupplyFromCity(c, a);
            if (money <= 50 || !war || enemy || units >= 19) continue;
            for (int i = 0; i < MercenaryCount; i++)
            {
                int offer = Mercenaries + i * MercenaryBytes;
                if (m.I16(offer + 8) < 0 || PlaceAt(offer) != CityPlace(c) || m.I16(Army.UnitAt(a, Army.UnitCount - 1) + Unit.Troops) != 0) continue;
                if (Fixed(Fixes.Spending) && Wages(a) + m.I16(offer + 8) / 200 * m.I16(UnitType.At(m.I16(offer + 6)) + UnitType.Price) * m.I16(offer + 10) / 5 > m.I16(army + Army.Money)) continue;
                units = ArmyUnits(a);
                int unit = Army.UnitAt(a, units);
                m.SetI16(unit + Unit.Label, m.I16(offer + 4));
                CopyString(MercenaryNames + m.I16(offer + 4) * 20, unit + Unit.Name);
                m.SetI16(unit + Unit.Troops, m.I16(offer + 8));
                m.SetI16(unit + Unit.Type, m.I16(offer + 6));
                m.SetI16(unit + Unit.Quality, m.I16(offer + 10));
                m.SetI16(offer + 8, -1);
            }
        }
    }

    /// <summary>
    /// A city that can supply an army, original 0x44E670: its own first, the capital best of all, during a war also others that
    /// are no enemies. If none is near, the closest own one.
    /// </summary>
    private int FindSupplies(int a)
    {
        bool war = IsAtWar(m.I16(CurrentNation));
        short need = (short)(ArmyTroops(a) / 1000);
        int found = -1, nearest = 1000;
        for (int c = 0; c < City.Count; c++)
        {
            int city = City.At(c), owner = m.I16(city + City.Owner), supplies = m.I16(city + City.Supplies);
            bool own = owner == m.I16(CurrentNation);
            if (!(own && need < supplies) && !(war && m.I16(CurrentNationRecord + Nation.Relations + owner * 2) < Relation.War && need + 80 < supplies
                && need / 5 < m.I16(Army.At(a) + Army.Money))) continue;
            int distance = Distance(CityPlace(c), ArmyPlace(a)) + (!own ? 20 : IsCapital(c) ? -20 : 0);
            if (distance < nearest) (found, nearest) = (c, distance);
        }
        if (found > -1 && (m.I16(City.At(found) + City.Owner) == m.I16(CurrentNation) || nearest <= 15)) return found;
        nearest = 1000;
        for (int c = 0; c < City.Count; c++)
            if (m.I16(City.At(c) + City.Owner) == m.I16(CurrentNation) && Distance(CityPlace(c), ArmyPlace(a)) < nearest)
                (found, nearest) = (c, Distance(CityPlace(c), ArmyPlace(a)));
        return found;
    }

    /// <summary>The enemy city that is the best target, original 0x44ECE4. Its value includes the way again at the end.</summary>
    private (int City, short Value, short Distance) FindCityToAttack(int a)
    {
        int strength = SiegeStrength(a), found = -1;
        short best = -10000, way = 0;
        for (int c = 0; c < City.Count; c++)
        {
            int city = City.At(c);
            if (!AtWarWithCurrent(m.I16(city + City.Owner)) || !CanReach(a, CityPlace(c))) continue;
            int distance = Distance(ArmyPlace(a), CityPlace(c)), defence = CityStrength(c);
            if (m.I16(Army.At(a) + Army.Owner) == m.I16(city + City.Allegiance)) defence = defence * 9 / 10;
            int value = strength * 110 / defence - distance;
            if (IsOverseas(CityPlace(c), ArmyPlace(a))) value -= value / 2;
            if (strength > defence && distance < 7) value *= 2;
            if (IsCapital(c) && defence * 2 / 3 < strength) value *= 2;
            if (value > best) (found, best, way) = (c, (short)value, (short)distance);
        }
        return (found, (short)(best + way), way);
    }

    /// <summary>The enemy army that is the best target, original 0x44EE60.</summary>
    private (int Army, short Value, short Distance) FindArmyToAttack(int a)
    {
        int strength = FieldStrength(a), found = -1;
        short best = -10000, way = 0;
        for (int other = 0; other < m.I16(ArmyCount); other++)
        {
            int army = Army.At(other);
            if (m.I16(army + Army.Owner) < 0 || m.I16(army + Army.Cell) < 0 || !AtWarWithCurrent(m.I16(army + Army.Owner)) || !CanReach(a, ArmyPlace(other))) continue;
            int distance = Distance(ArmyPlace(a), ArmyPlace(other)), defence = FieldStrength(other);
            int value = strength * 110 / Divisor(defence, strength) - distance;
            if (IsOverseas(ArmyPlace(other), ArmyPlace(a))) value -= value / 2;
            value = Math.Min(1000, value);
            if (strength > defence && distance < 7) value += 1000;
            if (value > best) (found, best, way) = (other, (short)value, (short)distance);
        }
        return (found, (short)(best + way), way);
    }

    /// <summary>Goes to the nearest mercenaries within 19 squares, original 0x44E84C. Returns what <see cref="March"/> does.</summary>
    private bool GoToMercenaries(int a)
    {
        int found = -1, nearest = 1000;
        for (int i = 0; i < MercenaryCount; i++)
        {
            int offer = Mercenaries + i * MercenaryBytes;
            if (m.I16(offer + 8) < 0 || Distance(ArmyPlace(a), PlaceAt(offer)) > 19) continue;
            int c = FindCity(m.I16(offer), m.I16(offer + 2)), distance = Distance(ArmyPlace(a), CityPlace(c));
            if (m.I16(CurrentNationRecord + Nation.Relations + m.I16(City.At(c) + City.Owner) * 2) < Relation.War && distance < nearest) (found, nearest) = (offer, distance);
        }
        return found < 0 || March(a, PlaceAt(found));
    }

    /// <summary>
    /// An army that has not moved goes to the capital, or, if one of the nation's armies is near it, to the nearest city of
    /// anyone, original 0x44EBE8.
    /// </summary>
    private void GoHome(int a, bool wayLeft)
    {
        int capital = m.I16(CurrentNationRecord + Nation.Capital), found = capital;
        bool guarded = Enumerable.Range(0, m.I16(ArmyCount))
            .Any(other => m.I16(Army.At(other) + Army.Owner) == m.I16(CurrentNation) && Distance(CityPlace(capital), ArmyPlace(other)) < 10);
        if (guarded) found = Enumerable.Range(0, City.Count).MinBy(c => Distance(ArmyPlace(a), CityPlace(c)));
        March(a, CityPlace(found), wayLeft);
    }

    /// <summary>Original 0x44F608.</summary>
    private void MoveComputerFleets()
    {
        m.SetU8(FleetsMove, 1);
        int count = m.I16(FleetCount);
        for (int f = 0; f < count; f++)
        {
            int fleet = Fleet.At(f);
            if (m.I16(fleet + Fleet.Owner) != m.I16(CurrentNation) || m.I16(fleet + Fleet.Countdown) != -1) continue;
            SupplyComputerFleet(f);
            int harbour = FindHarbour(f);
            if (m.I16(fleet + Fleet.RouteX) >= 0) Sail(f, PlaceAt(fleet + Fleet.RouteX), fromHere: false);
            else if (m.I16(fleet + Fleet.Moves) > 0)
            {
                (int enemy, short value, int lastDistance) = FindFleetToAttack(f);
                if (value > Worthwhile) Sail(f, FleetPlace(enemy), lastDistance > 0 || Fixed(Fixes.Leftovers));
                else if (harbour > -1) Sail(f, CityPlace(harbour), lastDistance > 0 || Fixed(Fixes.Leftovers));
            }
        }
    }

    /// <summary>Supplies from every city up to three squares away, original 0x44E5DC.</summary>
    private void SupplyComputerFleet(int f)
    {
        short money = m.I16(Fleet.At(f) + Fleet.Money);
        for (int c = 0; c < City.Count; c++)
        {
            int city = City.At(c), owner = m.I16(city + City.Owner);
            if (Distance(CityPlace(c), FleetPlace(f)) < 4 && (owner == m.I16(CurrentNation)
                || (m.I16(CurrentNationRecord + Nation.Relations + owner * 2) < Relation.War && m.I16(city + City.Supplies) > 0 && money > 0)))
                SupplyFleetFromCity(c, f);
        }
    }

    /// <summary>A place on the coast of an open sea, original 0x44E920.</summary>
    private bool IsCoast((int X, int Y) at)
    {
        for (int x = at.X - 1; x <= at.X + 1; x++)
            for (int y = at.Y - 1; y <= at.Y + 1; y++)
                if (m.I16(Cell(x, y)) < 2) return !IsClosedSea(at.X, at.Y);
        return false;
    }

    /// <summary>A coastal city that can supply a fleet, original 0x44E9A8: its own first, or else the closest own one.</summary>
    private int FindHarbour(int f)
    {
        int found = -1, nearest = 1000;
        for (int c = 0; c < City.Count; c++)
        {
            int city = City.At(c), owner = m.I16(city + City.Owner), supplies = m.I16(city + City.Supplies);
            bool own = owner == m.I16(CurrentNation);
            if (!(own && supplies > 20) && !(m.I16(CurrentNationRecord + Nation.Relations + owner * 2) < Relation.War && supplies > 120
                && m.I16(Fleet.At(f) + Fleet.Money) > 10)) continue;
            if (!IsCoast(CityPlace(c))) continue;
            int distance = Distance(CityPlace(c), FleetPlace(f));
            if (!own) distance += 50;
            else if (distance == 1 && m.I16(Fleet.At(f) + Fleet.Supplies) > 0) distance = -1;
            if (distance < nearest) (found, nearest) = (c, distance);
        }
        if (found > -1 && (m.I16(City.At(found) + City.Owner) == m.I16(CurrentNation) || nearest <= 30)) return found;
        nearest = 1000;
        for (int c = 0; c < City.Count; c++)
            if (m.I16(City.At(c) + City.Owner) == m.I16(CurrentNation) && IsCoast(CityPlace(c)) && Distance(CityPlace(c), FleetPlace(f)) < nearest)
                (found, nearest) = (c, Distance(CityPlace(c), FleetPlace(f)));
        return found;
    }

    /// <summary>The enemy fleet that is the best target, original 0x44F4F8. Those at their own cities are left alone.</summary>
    private (int Fleet, short Value, int LastDistance) FindFleetToAttack(int f)
    {
        int strength = FleetStrength(f), found = -1, last = 0;
        short best = -10000, way = 0;
        for (int other = 0; other < m.I16(FleetCount); other++)
        {
            int fleet = Fleet.At(other), owner = m.I16(fleet + Fleet.Owner);
            if (owner < 0 || !AtWarWithCurrent(owner) || m.I16(fleet + Fleet.Countdown) != -1) continue;
            last = 0;
            if (CityOfNationNextTo(owner, m.I16(fleet + Fleet.X), m.I16(fleet + Fleet.Y)) != -1) continue;
            int distance = Distance(FleetPlace(f), FleetPlace(other)), defence = FleetStrength(other);
            int value = strength * 100 / Divisor(defence, strength) - distance;
            last = distance;
            if (strength > defence && distance < 18) value *= 2;
            if (value > best) (found, best, way) = (other, (short)value, (short)distance);
        }
        return (found, (short)(best + way), last);
    }
}
