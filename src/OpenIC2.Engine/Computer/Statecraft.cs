using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

/// <summary>What the computer does for a nation as a whole.</summary>
public sealed partial class Game
{
    /// <summary>A nation's standing for the computer's diplomacy, original 0x44FAA0.</summary>
    private (int Partners, bool StrongAlly, bool War) Standing(int nation)
    {
        (int partners, bool strong, bool war) = (0, false, false);
        for (int n = 0; n < NationCount; n++)
        {
            short relation = m.I16(Nation.At(nation) + Nation.Relations + n * 2);
            if (relation == Relation.War) war = true;
            if (relation == Relation.Alliance && m.I16(CurrentNationRecord + Nation.Cities) < m.I16(Nation.At(nation) + Nation.Cities) + m.I16(Nation.At(n) + Nation.Cities)) strong = true;
            if (relation == Relation.Trade) partners++;
        }
        return (partners, strong, war);
    }

    /// <summary>
    /// Wars, alliances and trade, original 0x44FB7C. The computer makes no offers to a human player here; those come at the
    /// start of the player's turn.
    /// </summary>
    private void ConductDiplomacy()
    {
        int self = m.I16(CurrentNation), record = CurrentNationRecord;
        short RelationTo(int n) => m.I16(record + Nation.Relations + n * 2);
        bool Lives(int n) => m.I16(Nation.At(n) + Nation.Unity) > 0;
        bool Human(int n) => m.U8(Nation.At(n) + Nation.Human) != 0;

        // The weakest neighbour is attacked, but not in winter, during a war, or when many men are under arms.
        int power = m.I32(record + Nation.Wealth) / 20000 * (m.I16(record + Nation.Unity) / 100), victim = -1, best = 10;
        // The original only sets this below. If every other nation is ruled out it uses what its stack holds: the 49th letter of
        // the title it has just made. A title of 48 letters ends there, with a zero. For shorter ones that place holds rests of
        // earlier calls, most often not zero.
        bool busy = TurnTitle.Length != 48 && !Fixed(Fixes.Leftovers);
        for (int n = 0; n < NationCount; n++)
        {
            if (n == self || !Lives(n) || m.I16(Nation.At(n) + Nation.Relations + self * 2) is >= Relation.War or < 0) continue;
            (int partners, _, bool war) = Standing(self);
            busy = war || m.I16(record + Nation.Mobilization) > 40 || m.I16(Season) == Winter;
            (int othersPartners, bool strongAlly, _) = Standing(n);
            short othersPower = Math.Max((short)1, (short)(m.I16(Nation.At(n) + Nation.Unity) / 100 * (m.I32(Nation.At(n) + Nation.Wealth) / 20000)));
            int advantage = power * 8 / othersPower;
            if (!busy && !strongAlly && AreNeighbours(n, self) && advantage > best) (victim, best) = (n, advantage);
            else if (m.I16(Nation.At(n) + Nation.Relations + self * 2) == Relation.Peace && partners < 3 && othersPartners < 3 && !Human(n))
                SetRelation(self, n, Relation.Trade);
        }
        if (victim > -1 && Random(10) == 0)
        {
            SetRelation(self, victim, Relation.War);
            busy = true;
        }

        // An alliance against a neighbour who is at war already.
        if (!busy && Random(20) == 0)
            for (int n = 0; n < NationCount; n++)
            {
                if (!AreNeighbours(self, n) || RelationTo(n) is >= Relation.Alliance or < 0 || !Lives(n) || Standing(n).StrongAlly) continue;
                for (int ally = 0; ally < NationCount; ally++)
                {
                    if (Human(ally) || m.I16(Nation.At(ally) + Nation.Relations + n * 2) != Relation.War || ally == self || CountWars(ally) > 1 || busy
                        || m.I16(Nation.At(n) + Nation.Cities) >= m.I16(record + Nation.Cities) + m.I16(Nation.At(ally) + Nation.Cities)) continue;
                    SetRelation(self, ally, Relation.Alliance);
                    busy = true;
                }
            }

        for (int n = 0; n < NationCount; n++)
            if (n != self && RelationTo(n) == Relation.Peace && Lives(n) && TradePartners(self) < 3 && TradePartners(n) < 3 && !Human(n))
                SetRelation(self, n, Relation.Trade);

        // Richer partners take the place of poorer ones.
        for (int partner = 0; partner < NationCount; partner++)
            for (int n = 0; n < NationCount; n++)
            {
                if (n == self || !Lives(n) || RelationTo(partner) != Relation.Trade || RelationTo(n) != Relation.Peace
                    || m.I16(Nation.At(partner) + Nation.TaxBase) >= m.I16(Nation.At(n) + Nation.TaxBase) || TradePartners(n) >= 3 || Human(n)) continue;
                SetRelation(self, partner, Relation.Peace);
                SetRelation(self, n, Relation.Trade);
            }
    }

    /// <summary>Original 0x44FB50.</summary>
    private int CountWars(int nation) =>
        Enumerable.Range(0, NationCount).Count(n => m.I16(Nation.At(nation) + Nation.Relations + n * 2) == Relation.War);

    /// <summary>Recruits, taxes, fleets, and armies and fleets that join, original 0x44FFBC.</summary>
    private void ManageNation()
    {
        int record = CurrentNationRecord, own = 0, danger = 0;
        short RelationTo(int n) => m.I16(record + Nation.Relations + n * 2);
        for (int n = 0; n < NationCount; n++)
        {
            if (RelationTo(n) == Relation.War) danger += 15000;
            if (RelationTo(n) == Relation.Alliance) own += 6000;
        }
        (int X, int Y) capital = CityPlace(m.I16(record + Nation.Capital));
        for (int a = 0; a < m.I16(ArmyCount); a++)
        {
            int owner = m.I16(Army.At(a) + Army.Owner);
            if (owner < 0) continue;
            int strength = FieldStrength(a), distance = Distance(capital, ArmyPlace(a));
            if (owner == m.I16(CurrentNation)) own += strength;
            if (RelationTo(owner) == Relation.Alliance) own += strength / 2;
            if (RelationTo(owner) == Relation.War) danger += strength;
            if (distance < 10 && owner != m.I16(CurrentNation)) danger += strength / 4;
            if (distance < 20 && RelationTo(owner) == Relation.War) danger += strength / 2;
        }
        if (own < danger) RaiseTroops(danger - own);

        if (m.I16(Week) == 11)
        {
            int tax = record + Nation.Tax, treasury = m.I32(record + Nation.Treasury);
            short unity = m.I16(record + Nation.Unity);
            if (unity < 650 || treasury > m.I32(record + Nation.Wealth) / 2000) m.SetI16(tax, Math.Max((short)5, (short)(m.I16(tax) - 6)));
            if (treasury < 0 || (own <= danger && treasury < 1000)) m.SetI16(tax, Math.Min((short)40, (short)(m.I16(tax) + 9)));
            if (treasury > 0 && unity < 500) m.SetI16(tax, 0);
        }
        OrderFleet();
        TidyArmies();
        JoinSmallArmies();
        JoinSmallFleets();
    }

    /// <summary>
    /// Mobilises trained recruits and hires new ones, up to eight in a turn, until their strength meets the danger,
    /// original 0x4504F4.
    /// </summary>
    private void RaiseTroops(int need)
    {
        int nation = m.I16(CurrentNation), record = CurrentNationRecord;
        const int trained = 24;
        bool armyNear = false;
        int ready = 0;
        for (int i = 0; i < Nation.RecruitCount; i++)
        {
            int recruit = Nation.RecruitAt(nation, i);
            if (m.I16(recruit + Recruit.Troops) <= 0 || m.I16(recruit + Recruit.State) != trained) continue;
            ready++;
            for (int a = 0; a < m.I16(ArmyCount); a++)
                if (m.I16(Army.At(a) + Army.Owner) == nation && Distance(ArmyPlace(a), CityPlace(m.I16(recruit + Recruit.City))) < 6) armyNear = true;
        }

        // Without an army nearby they wait until there are four of them. Those that leave let the others move up in the
        // queue, and the original skips the next one.
        int strength = 0, mobilised = 0;
        for (int i = 0; i < Nation.RecruitCount; i++)
        {
            int recruit = Nation.RecruitAt(nation, i);
            if (m.I16(recruit + Recruit.Troops) <= 0) continue;
            short value = (short)Strength(recruit);
            strength += value;
            if (m.I16(recruit + Recruit.State) == trained && mobilised < need && (armyNear || ready > 3) && MobiliseUnit(nation, i)) mobilised += value;
        }

        int city = ChooseRecruitingCity(), hired = 0;
        for (int i = 0; i < Nation.RecruitCount && hired < 8; i++)
        {
            int recruit = Nation.RecruitAt(nation, i), mobilization = record + Nation.Mobilization;
            if (m.I16(recruit + Recruit.Troops) != 0 || strength >= need || m.I16(mobilization) >= 100
                || (m.I32(record + Nation.Wealth) / -500 >= m.I32(record + Nation.Treasury) && hired > 2)) continue;
            HireRecruit(recruit, city);
            strength += Strength(recruit);
            short troops = m.I16(recruit + Recruit.Troops);
            Add32(record + Nation.Treasury, -(troops / 200 * m.I16(UnitType.At(m.I16(recruit + Recruit.Type)) + UnitType.RecruitPrice)));
            m.SetI16(mobilization, Math.Min((short)100, (short)(troops * 1000 / m.I32(record + Nation.Wealth) + m.I16(mobilization) + 1)));
            hired++;
        }

        int Strength(int recruit) =>
            m.I16(recruit + Recruit.Troops) / 100 * m.I16(UnitType.At(m.I16(recruit + Recruit.Type)) + UnitType.FieldStrength);
    }

    /// <summary>A recruit of a random type and size, original 0x4501F4.</summary>
    private void HireRecruit(int recruit, int city)
    {
        int type = Random(100) switch { < 35 => 0, < 60 => 1, < 75 => 2, < 90 => 3, _ => 4 };
        short largest = m.I16(UnitType.At(type) + UnitType.StandardSize);
        short troops = (short)(Random(largest / 5 << 2) + largest / 3);
        m.SetI16(recruit + Recruit.Troops, Math.Min((short)(troops - troops % 100), largest));
        m.SetI16(recruit + Recruit.Type, type);
        m.SetI16(recruit + Recruit.State, 0);
        m.SetI16(recruit + Recruit.City, city);
    }

    /// <summary>
    /// The capital, or during a war, if it has an army and enough recruits, the own city nearest to an enemy's capital that is
    /// well fortified and has fewer recruits. Original 0x4502E0.
    /// </summary>
    private int ChooseRecruitingCity()
    {
        int nation = m.I16(CurrentNation), record = CurrentNationRecord, capital = m.I16(record + Nation.Capital);
        bool guarded = Enumerable.Range(0, m.I16(ArmyCount))
            .Any(a => m.I16(Army.At(a) + Army.Owner) == nation && Distance(ArmyPlace(a), CityPlace(capital)) < 15);
        int all = Enumerable.Range(0, Nation.RecruitCount).Count(i => m.I16(Nation.RecruitAt(nation, i) + Recruit.Troops) > 0);
        int atCapital = RecruitsAt(capital);
        if (!guarded || !IsAtWar(nation) || all / 3 >= atCapital) return capital;

        int found = -1, nearest = 1000;
        for (int enemy = 0; enemy < NationCount; enemy++)
        {
            if (m.I16(record + Nation.Relations + enemy * 2) != Relation.War) continue;
            (int X, int Y) goal = CityPlace(m.I16(Nation.At(enemy) + Nation.Capital));
            int i = 0;
            do
            {
                int c = m.I16(record + Nation.CityList + i * 2);
                if (m.I16(City.At(c) + City.Fort) <= 74 || RecruitsAt(c) >= atCapital || Distance(CityPlace(c), goal) >= nearest) continue;
                (found, nearest) = (c, Distance(CityPlace(c), goal));
            }
            while (++i != City.Count - 1 && m.I16(record + Nation.CityList + i * 2) != -1);
        }
        return found > -1 ? found : capital;

        int RecruitsAt(int c) => Enumerable.Range(0, Nation.RecruitCount)
            .Count(i => m.I16(Nation.RecruitAt(nation, i) + Recruit.Troops) > 0 && m.I16(Nation.RecruitAt(nation, i) + Recruit.City) == c);
    }

    /// <summary>Another fleet for a rich nation, original 0x450768: one, or two from 51 cities on, or three from 101.</summary>
    private void OrderFleet()
    {
        int nation = m.I16(CurrentNation), cities = m.I16(CurrentNationRecord + Nation.Cities);
        if (m.I16(FleetCount) >= 99 || m.I32(CurrentNationRecord + Nation.Treasury) <= 3000) return;
        int fleets = 0;
        for (int f = 0; f < m.I16(FleetCount); f++)
            if (m.I16(Fleet.At(f) + Fleet.Owner) == nation) fleets += m.I16(Fleet.At(f) + Fleet.Countdown) > -1 ? 4 : 1;
        if (fleets != 0 && !(fleets == 1 && cities > 50) && !(fleets == 2 && cities > 100)) return;
        int city = FindShipyard(nation);
        if (city > -1) StartFleet(nation, city, Math.Min((short)100, (short)(cities + 50)));
    }

    /// <summary>
    /// Small regular units take in others that are smaller still, and mercenaries that are hardly worth their pay go,
    /// original 0x450858. The original does not look at the last unit's place.
    /// </summary>
    private void TidyArmies()
    {
        int count = m.I16(ArmyCount);
        for (int a = 0; a < count; a++)
        {
            if (m.I16(Army.At(a) + Army.Owner) != m.I16(CurrentNation)) continue;
            for (int u = 0; u < Army.UnitCount - 1; u++)
            {
                int unit = Army.UnitAt(a, u);
                if (m.I16(unit + Unit.Troops) > 0 && m.I16(unit + Unit.Label) == 0 && m.I16(unit + Unit.Troops) < StandardSize(unit) * 2 / 3)
                    for (int v = u + 1; v < Army.UnitCount; v++)
                    {
                        int other = Army.UnitAt(a, v);
                        if (m.I16(other + Unit.Troops) <= 0 || m.I16(other + Unit.Label) != 0 || m.I16(other + Unit.Type) != m.I16(unit + Unit.Type)
                            || m.I16(other + Unit.Troops) >= StandardSize(unit) / 3) continue;
                        Add16(unit + Unit.Troops, m.I16(other + Unit.Troops));
                        m.SetI16(unit + Unit.Quality, (m.I16(unit + Unit.Quality) + m.I16(other + Unit.Quality)) / 2);
                        RemoveUnit(a, v);
                        break;
                    }
                if (m.I16(unit + Unit.Troops) > 0 && m.I16(unit + Unit.Label) > 0 && m.I16(unit + Unit.Troops) < StandardSize(unit) / 6) RemoveUnit(a, u);
            }
        }

        int StandardSize(int unit) => m.I16(UnitType.At(m.I16(unit + Unit.Type)) + UnitType.StandardSize);
    }

    /// <summary>One army of less than 20,000 men a turn goes to another within 17 squares, at once, original 0x4509F0.</summary>
    private void JoinSmallArmies()
    {
        for (int a = 0; a < m.I16(ArmyCount); a++)
        {
            int army = Army.At(a);
            if (m.I16(army + Army.Owner) != m.I16(CurrentNation) || ArmyTroops(a) >= 20000 || m.I16(army + Army.Cell) < 0) continue;
            for (int b = 0; b < m.I16(ArmyCount); b++)
            {
                int other = Army.At(b);
                if (a == b || m.I16(other + Army.Owner) != m.I16(CurrentNation) || Distance(ArmyPlace(a), ArmyPlace(b)) >= 18
                    || ArmyUnits(a) + ArmyUnits(b) >= Army.UnitCount || ArmyTroops(b) >= 80000 || m.I16(other + Army.Cell) < 0) continue;
                TakeGoods(other, army);
                while (m.I16(Army.UnitAt(a, 0) + Unit.Troops) > 0) MoveUnit(a, b, 0);
                return;
            }
        }
    }

    /// <summary>One fleet of less than 40 ships a turn is joined by another within 33 squares, original 0x450B30.</summary>
    private void JoinSmallFleets()
    {
        for (int f = 0; f < m.I16(FleetCount); f++)
        {
            int fleet = Fleet.At(f);
            if (m.I16(fleet + Fleet.Owner) != m.I16(CurrentNation) || m.I16(fleet + Fleet.Ships) >= 40 || !IsFree(fleet)) continue;
            for (int g = 0; g < m.I16(FleetCount); g++)
            {
                int other = Fleet.At(g);
                if (f == g || m.I16(other + Fleet.Owner) != m.I16(CurrentNation) || Distance(FleetPlace(f), FleetPlace(g)) >= 34
                    || m.I16(fleet + Fleet.Ships) + m.I16(other + Fleet.Ships) >= 100 || !IsFree(other)) continue;
                foreach (int field in (ReadOnlySpan<int>)[Fleet.Ships, Fleet.Money, Fleet.Supplies]) Add16(fleet + field, m.I16(other + field));
                DrawFleet(f);
                RemoveFleet(g);
                return;
            }
        }

        bool IsFree(int fleet) => m.I16(fleet + Fleet.Army) == -1 && m.I16(fleet + Fleet.Countdown) == -1;
    }
}
