using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

public sealed partial class Game
{
    /// <summary>An army's strength against a city; archers count three times, original 0x44A930.</summary>
    private int SiegeStrength(int a)
    {
        int strength = 0;
        for (int u = 0; u < Army.UnitCount; u++)
        {
            int unit = Army.UnitAt(a, u);
            strength += m.I16(unit + Unit.Troops) * (m.I16(unit + Unit.Type) == UnitType.Archers ? 3 : 1);
        }
        return strength / 80 * m.I16(Army.At(a) + Army.Morale);
    }

    /// <summary>An army's strength in the field, original 0x44A8CC.</summary>
    private int FieldStrength(int a)
    {
        int strength = 0;
        for (int u = 0; u < Army.UnitCount; u++)
        {
            int unit = Army.UnitAt(a, u);
            strength += m.I16(UnitType.At(m.I16(unit + Unit.Type)) + UnitType.FieldStrength) * m.I16(unit + Unit.Troops) / 100;
        }
        return strength / 80 * m.I16(Army.At(a) + Army.Morale);
    }

    /// <summary>A fleet's strength, helped by the army aboard and by luck, original 0x44AA54.</summary>
    private int FleetStrength(int f)
    {
        int fleet = Fleet.At(f);
        int strength = m.I16(fleet + Fleet.Ships) * m.I16(fleet + Fleet.Condition) / 10;
        if (m.I16(fleet + Fleet.Army) > -1) strength += SiegeStrength(m.I16(fleet + Fleet.Army)) / 50;
        return strength + Random(4) * (strength / 10);
    }

    /// <summary>An army storms a city, original 0x44B27C.</summary>
    public void AttackCity(int a, int c)
    {
        int city = City.At(c), army = Army.At(a), attack = SiegeStrength(a);
        if (m.I16(city + City.Fort) > 100) m.SetI16(city + City.Fort, m.I16(city + City.Fort) % 100);
        int defence = CityStrength(c);
        if (m.I16(army + Army.Owner) == m.I16(city + City.Allegiance)) defence = defence * 9 / 10;

        Batter(city + City.Loyalty, defence, attack);
        Batter(city + City.Fort, defence, attack);
        Batter(city + City.Population, defence, attack);
        m.SetI16(city + City.Population, Math.Max(m.I16(city + City.Population), (short)(m.I16(city + City.MaxPopulation) / 6 + 1)));
        DrawCity(c);

        short losses = Math.Max((short)1, Math.Min((short)15, (short)(defence * 6 / Divisor(attack, defence))));
        short attacker = m.I16(army + Army.Owner);
        DamageArmy(a, losses);
        m.SetI16(army + Army.Moves, 0);
        int defender = m.I16(city + City.Owner);
        bool computer = !CurrentIsHuman;
        byte[] owner = NationName(defender);
        if (attack <= defence)
        {
            events.PlaySound(6);
            AddNews(NationName(attacker), Text(" fails to capture "), CityName(c), Text("   ("), owner, Text(")."));
            if (computer) events.ComputerAttackedTown(c, defender);
            return;
        }
        events.PlaySound(7);
        AddNews(CityName(c), Text("   ("), owner, Text(")  falls to "), NationName(attacker), Text("."));
        CaptureCity(c, a);
        if (computer) events.ComputerAttackedTown(c, defender);
    }

    /// <summary>An attack lowers one of a city's figures, to three quarters at worst, original 0x44B230.</summary>
    private void Batter(int address, int defence, int attack)
    {
        int value = m.I16(address);
        short left = Math.Min((short)(value * 19 / 20 + 1), (short)(value * defence / Divisor(attack, defence)));
        m.SetI16(address, Math.Max((short)(value * 3 / 4), left));
    }

    /// <summary>A city changes hands by force, original 0x44BB18.</summary>
    private void CaptureCity(int c, int a)
    {
        int city = City.At(c), to = m.I16(Army.At(a) + Army.Owner), from = m.I16(city + City.Owner);
        MoveCityBetweenLists(c, to);
        int winner = Nation.At(to), loser = Nation.At(from);
        m.SetI16(winner + Nation.Unity, Math.Min((short)990, (short)(m.I16(winner + Nation.Unity) + 9)));
        Add32(winner + Nation.Wealth, m.I16(city + City.Population) * 3000);
        Add16(winner + Nation.Cities, 1);
        Add32(winner + Nation.Treasury, (short)CityTribute(c) * 4);
        Add16(winner + Nation.TaxBase, CityTribute(c) * 4);

        Add16(loser + Nation.Unity, -15);
        Add32(loser + Nation.Wealth, m.I16(city + City.Population) * -3000);
        Add16(loser + Nation.Cities, -1);
        Add16(loser + Nation.TaxBase, CityTribute(c) * -4);
        RemoveRecruitsOf(from, c);

        FrightenNeighbours(c, a);
        m.SetI16(city + City.Owner, to);
        short loyalty = m.I16(city + City.Loyalty);
        m.SetI16(city + City.Loyalty, m.I16(city + City.Allegiance) == to
            ? Math.Min((short)90, (short)(140 - loyalty))
            : Math.Max((short)40, Math.Min((short)60, (short)(100 - loyalty))));

        if (IsCapital(c))
        {
            bool goesOn = m.I16(loser + Nation.Unity) > 400 && m.I16(loser + Nation.Cities) > 6 && MoveCapital(from);
            if (!goesOn) ConquerNation(from, to);
        }
        else if (m.I16(loser + Nation.Cities) < 6) ConquerNation(from, to);
        DrawCity(c);
    }

    /// <summary>After a city falls, weak and unhappy cities near the army give up as well, original 0x44BA1C.</summary>
    private void FrightenNeighbours(int fallen, int a)
    {
        short to = m.I16(Army.At(a) + Army.Owner);
        int attack = SiegeStrength(a);
        for (int c = 0; c < City.Count; c++)
        {
            int city = City.At(c);
            short owner = m.I16(city + City.Owner);
            if (owner != m.I16(City.At(fallen) + City.Owner) || c == fallen || IsCapital(c)) continue;
            if (Distance(city + City.X, Army.At(a)) >= 10) continue;
            int defence = CityStrength(c);
            if (m.I16(city + City.Allegiance) == to) defence /= 3;
            if (m.I16(Nation.At(owner) + Nation.Unity) < 650 && defence < attack && m.I16(city + City.Loyalty) < 65)
                ChangeAllegiance(c, to, duringCapture: true);
        }
    }

    /// <summary>A nation that lost its capital picks another, strong and far from the old one, original 0x44BD2C.</summary>
    private bool MoveCapital(int nation)
    {
        int n = Nation.At(nation);
        Add16(n + Nation.Unity, -50);
        int capital = -1;
        short best = 0;
        for (int c = 0; c < City.Count; c++)
        {
            if (m.I16(City.At(c) + City.Owner) != nation) continue;
            short distance = Distance(City.At(c) + City.X, City.At(m.I16(n + Nation.Capital)) + City.X);
            if (distance <= 10) continue;
            short appeal = (short)(CityStrength(c) / 10 / distance);
            if (appeal > best) (capital, best) = (c, appeal);
        }
        if (capital < 0) return false;
        AddNews(NationName(nation), Text(" have moved their capital to "), CityName(capital), Text("."));
        MakeCapital(nation, capital);
        return true;
    }

    /// <summary>A nation is conquered and everything it has left goes to the winner, original 0x44C528.</summary>
    private void ConquerNation(int nation, int conqueror)
    {
        int loser = Nation.At(nation), winner = Nation.At(conqueror);
        events.PlaySound(10);
        for (int c = 0; c < City.Count; c++)
        {
            int city = City.At(c);
            if (m.I16(city + City.Owner) != nation) continue;
            MoveCityBetweenLists(c, conqueror);
            m.SetI16(city + City.Owner, conqueror);
            DrawCity(c);
            short loyalty = m.I16(city + City.Loyalty);
            m.SetI16(city + City.Loyalty, m.I16(city + City.Allegiance) == conqueror
                ? Math.Min((short)80, (short)(120 - loyalty))
                : Math.Min((short)70, Math.Max((short)40, (short)(100 - loyalty))));
            Add16(city + City.Loyalty, Random(6));
            Add16(winner + Nation.Cities, 1);
            Add32(winner + Nation.Wealth, m.I16(city + City.Population) * 3000);
            Add32(winner + Nation.Treasury, (short)CityTribute(c) * 6);
            Add16(winner + Nation.TaxBase, CityTribute(c) * 4);
        }
        m.SetI16(winner + Nation.Unity, Math.Min((short)990, (short)(m.I16(winner + Nation.Unity) + 50)));
        if (m.I32(loser + Nation.Treasury) > 0) Add32(winner + Nation.Treasury, m.I32(loser + Nation.Treasury));

        for (int n = 0; n < NationCount; n++)
        {
            SetRelation(nation, n, Relation.Peace, conquest: true);
            if (!AreNeighbours(nation, n) || n == conqueror) continue;
            if (n < 16) SetNeighbour(conqueror, n);
            SetNeighbour(n, conqueror);
        }
        RemoveUnitsOf(nation, conqueror);

        byte[] rule = Text(new string('-', 59));
        AddNews(rule);
        if (Fixed(Fixes.ConquestNews)) AnnounceConqueredNation(nation, conqueror);
        else AddNews(NationName(conqueror), Text(" conquers "), NationName(nation), Text("."));
        AddNews(rule);
        events.NationDisabled(nation);
        m.SetI16(loser + Nation.Conqueror, conqueror);
        if (m.U8(loser + Nation.Human) != 0) DeposeLeader(nation);
        m.SetI16(loser + Nation.Unity, 0);
        short capital = m.I16(loser + Nation.Capital);
        m.SetI16(loser + Nation.Capital, -1);
        DrawCity(capital);
        for (int i = 0; i < Nation.RecruitCount; i++) m.SetI16(Nation.RecruitAt(nation, i) + Recruit.Troops, 0);
        events.RefreshWindows();
        if (m.I16(winner + Nation.Cities) >= City.Count)
        {
            // The whole map is won. The original uses the same screen as for a leader's fall.
            m.SetI16(FallenLeader, conqueror);
            events.HumanLeaderFalls(conqueror);
        }
    }

    private void AnnounceConqueredNation(int nation, int conqueror) =>
        AddNews(NationName(nation), Text(" is conquered by "), NationName(conqueror), Text("."));

    private bool AreNeighbours(int nation, int other) =>
        (uint)other < 16 && (m.U16(Nation.At(nation) + Nation.Neighbours) >> other & 1) != 0;

    private void SetNeighbour(int nation, int other)
    {
        if ((uint)other < 16) m.SetI16(Nation.At(nation) + Nation.Neighbours, m.U16(Nation.At(nation) + Nation.Neighbours) | 1 << other);
    }

    /// <summary>
    /// Two armies meet, original 0x44AEE4. With a human player on either side a battle opens; otherwise it is settled here.
    /// </summary>
    public void AttackArmy(int a, int d)
    {
        int attacker = Army.At(a), defender = Army.At(d);
        m.SetI16(attacker + Army.Moves, 0);
        bool Human(int army) => m.U8(Nation.At(m.I16(army + Army.Owner)) + Nation.Human) != 0;
        if (Human(attacker) || Human(defender))
        {
            m.SetI16(BattleWords, a);
            m.SetI16(BattleWords + 2, d);
            events.StartBattle();
            return;
        }

        events.PlaySound(9);
        int attack = FieldStrength(a), defence = FieldStrength(d);
        int winner = m.I16(attacker + Army.Owner), loser = m.I16(defender + Army.Owner);
        bool? fought = ComputerBattlesOnMap ? FightOnMap(a, d) : null;
        if (fought ?? defence < attack)
        {
            if (fought is null) DamageArmy(a, (short)(defence * 40 / attack));
            int troops = ArmyTroops(a);
            TakeGoods(attacker, defender);
            m.SetI16(attacker + Army.Supplies, Math.Min(m.I16(attacker + Army.Supplies), (short)(troops / 100)));
            GainExperience(a);
            RemoveArmy(d);
        }
        else
        {
            (winner, loser) = (loser, winner);
            if (fought is null) DamageArmy(d, (short)(attack * 40 / Divisor(defence)));
            TakeGoods(defender, attacker);      // here the original does not limit the supplies
            GainExperience(d);
            RemoveArmy(a);
        }

        // On the battle map the last units of both sides can fall together, see BattleOverDialog.Accept.
        int left = fought ?? defence < attack ? a : d;
        if (fought is not null && ArmyUnits(left) == 0 && Fixed(Fixes.Weakness)) RemoveArmy(left);

        Add16(Nation.At(loser) + Nation.Unity, -25);
        int unity = Nation.At(winner) + Nation.Unity;
        m.SetI16(unity, Math.Min((short)990, (short)(m.I16(unity) + 25)));
        AddNews(NationName(winner), Text(" destroys army of "), NationName(loser), Text("."));
        if (Random(5) < 2 && m.I16(Nation.At(loser) + Nation.Unity) > 500 && m.I16(Nation.At(loser) + Nation.Cities) > 7)
            MakePeace(winner, loser);
    }

    private void TakeGoods(int winner, int loser)
    {
        Add16(winner + Army.Money, m.I16(loser + Army.Money));
        Add16(winner + Army.Supplies, m.I16(loser + Army.Supplies));
    }

    /// <summary>The part of 0x44AEE4 that improves the winner's units.</summary>
    private void GainExperience(int a)
    {
        for (int u = 0; u < Army.UnitCount; u++)
        {
            int unit = Army.UnitAt(a, u);
            if (m.I16(unit + Unit.Troops) <= 0) continue;
            m.SetI16(unit + Unit.Quality, Math.Max((short)6, m.I16(unit + Unit.Quality)));
            if (Random(4) == 0) m.SetI16(unit + Unit.Quality, Math.Min((short)9, (short)(m.I16(unit + Unit.Quality) + 1)));
        }
    }

    /// <summary>The loser of a battle ends the war, and pays if it is the weaker side, original 0x450C68.</summary>
    public void MakePeace(int winner, int loser)
    {
        int w = Nation.At(winner), l = Nation.At(loser);
        // The original restarts the random generator from the two nations' numbers.
        m.SetI32(RandomSeed, winner + loser);
        int quarter = m.I16(l + Nation.TaxBase) / 4;
        short reparations = (short)(Random(quarter) + m.I16(l + Nation.Cities) * 10 + quarter);
        int winnerPower = m.I32(w + Nation.Wealth) / 100 * m.I16(w + Nation.Unity);
        int loserPower = m.I32(l + Nation.Wealth) / 100 * m.I16(l + Nation.Unity);
        int winnerArmies = 0, loserArmies = 0;
        for (int a = 0; a < m.I16(ArmyCount); a++)
        {
            short owner = m.I16(Army.At(a) + Army.Owner);
            if (owner == winner) winnerArmies += FieldStrength(a);
            if (owner == loser) loserArmies += FieldStrength(a);
        }
        EndWar(winner, loser, harsh: winnerPower >= loserPower && winnerArmies >= loserArmies, reparations);
    }

    /// <summary>
    /// The end of a war and what follows from it. Under harsh terms the loser gives up its agreements and pays. Otherwise the original never has a
    /// sum; two players can agree on one with <see cref="Fixes.Settlement"/>.
    /// </summary>
    private void EndWar(int winner, int loser, bool harsh, short reparations)
    {
        int w = Nation.At(winner), l = Nation.At(loser);
        short RelationOf(int nation, int other) => m.I16(Nation.At(nation) + Nation.Relations + other * 2);
        void AnnouncePeace(int one, int other) => AddNews(NationName(one), Text(" and "), NationName(other), Text(" have agreed to end their war."));

        SetRelation(winner, loser, Relation.Peace);
        if (!harsh) AnnouncePeace(winner, loser);
        else
        {
            AddNews(NationName(loser), Text(" sues "), NationName(winner), Text(" for peace and;"));
            AddNews(Text("    "), NationName(loser), Text(" ends all current trading agreements."));
            AddNews(Text("    "), NationName(loser), Text(JointPartner(loser) >= 0 ? "  ends all other alliances." : "  ends all current alliances."));
            if (reparations > 0 || !Fixed(Fixes.Settlement)) AddNews(Text("    "), NationName(loser), Text(" pays reparations of "), Amount(reparations), Text(" talents."));
            for (int n = 0; n < NationCount; n++)
                if (RelationOf(loser, n) is Relation.Trade or Relation.Alliance) SetRelation(loser, n, -10);
            Add32(l + Nation.Treasury, -reparations);
            Add32(w + Nation.Treasury, reparations);
        }

        for (int n = 0; n < NationCount; n++)
        {
            LeaveAlliesWar(winner, loser, n);
            LeaveAlliesWar(loser, winner, n);
        }

        // An ally still at war with the other side is let go; a computer ally far from that side makes peace as well.
        void LeaveAlliesWar(int nation, int enemy, int ally)
        {
            if (RelationOf(nation, ally) != Relation.Alliance || RelationOf(enemy, ally) != Relation.War || JointAllies(nation, ally)) return;
            SetRelation(nation, ally, -8);
            if (AreNeighbours(ally, enemy) || m.U8(Nation.At(ally) + Nation.Human) != 0) return;
            SetRelation(enemy, ally, -8);
            AnnouncePeace(enemy, ally);
        }
    }

    /// <summary>Two fleets fight, original 0x44B5D0.</summary>
    public void AttackFleet(int a, int d)
    {
        events.PlaySound(8);
        m.SetI16(Fleet.At(a) + Fleet.Moves, 0);
        int attack = FleetStrength(a), defence = FleetStrength(d);
        (int won, int lost, int strong, int weak) = defence < attack ? (a, d, attack, defence) : (d, a, defence, attack);
        int winner = m.I16(Fleet.At(won) + Fleet.Owner), loser = m.I16(Fleet.At(lost) + Fleet.Owner);
        int glory = m.I16(Fleet.At(lost) + Fleet.Ships) / 2;
        Add16(Nation.At(loser) + Nation.Unity, -glory);
        Add16(Nation.At(winner) + Nation.Unity, glory);
        DamageFleet(won, (short)weak, (short)strong);
        RemoveFleet(lost);
        int unity = Nation.At(winner) + Nation.Unity;
        m.SetI16(unity, Math.Min((short)990, m.I16(unity)));
        AddNews(NationName(winner), Text(" sinks fleet of "), NationName(loser), Text("."));
    }
}
