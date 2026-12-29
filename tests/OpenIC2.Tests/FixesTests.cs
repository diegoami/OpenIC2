using OpenIC2.Engine;
using Xunit;

namespace OpenIC2.Tests;

/// <summary>Each fix, off as in the original and on, in an invented world.</summary>
public class FixesTests
{
    private readonly GameMemory m = new();
    private readonly Game game;

    public FixesTests()
    {
        game = new Game(m, new NoGameEvents());
        for (int t = 0; t < 5; t++)
        {
            m.SetI16(UnitType.At(t) + UnitType.StandardSize, 1000);
            m.SetI16(UnitType.At(t) + UnitType.Moves, 3);
            m.SetI16(UnitType.At(t) + UnitType.Range, 20);
            m.SetI16(UnitType.At(t) + UnitType.Shots, 1);
            m.SetI16(UnitType.At(t) + UnitType.Exposure, 100);
            m.SetI16(UnitType.At(t) + UnitType.FieldStrength, 10);
            for (int other = 0; other < 5; other++) m.SetI16(Addresses.Matchups + t * 10 + other * 2, 10);
            for (int group = 0; group < 4; group++) m.SetI16(Addresses.Formations + t * 8 + group * 2, ((int[])[0, 1, 3, 4])[(group + t) % 4]);        // archers go with type 1
        }
        for (int n = 0; n < Addresses.NationCount; n++)
        {
            m.SetU8(Nation.At(n), (byte)('A' + n));
            m.SetI16(Nation.At(n) + Nation.Unity, 700);
            m.SetI32(Nation.At(n) + Nation.Wealth, 1_000_000);
            m.SetI16(Nation.At(n) + Nation.Capital, n);
            m.SetI16(Nation.At(n) + Nation.TaxBase, 400);
        }
        for (int c = 0; c < City.Count; c++)
        {
            m.SetI16(City.At(c) + City.Owner, c % 16);
            m.SetI16(City.At(c) + City.MaxPopulation, 50);
            m.SetI16(City.At(c) + City.Population, 50);
            m.SetI16(City.At(c) + City.Loyalty, 90);
            m.SetI16(City.At(c) + City.Allegiance, c % 16);
        }
        m.SetI16(Addresses.LastNews, -1);
    }

    private short Relation(int a, int b) => m.I16(Nation.At(a) + Nation.Relations + b * 2);

    private void Relate(int a, int b, short relation)
    {
        m.SetI16(Nation.At(a) + Nation.Relations + b * 2, relation);
        m.SetI16(Nation.At(b) + Nation.Relations + a * 2, relation);
    }

    private void Unit(int army, int u, int type = 0, short troops = 1000)
    {
        m.SetI16(Army.UnitAt(army, u) + Engine.Unit.Type, type);
        m.SetI16(Army.UnitAt(army, u) + Engine.Unit.Troops, troops);
        m.SetI16(Army.UnitAt(army, u) + Engine.Unit.Quality, 6);
    }

    [Theory]
    [InlineData(Fixes.None, 3)]
    [InlineData(Fixes.Settlement, -18)]
    public void PlayersWhoSettleEndTheirWar(Fixes fixes, short after)
    {
        game.Fixes = fixes;
        m.SetI16(Addresses.ArmyCount, 2);
        for (int side = 0; side < 2; side++)
        {
            m.SetU8(Nation.At(side) + Nation.Human, 1);
            m.SetI16(Army.At(side) + Army.Owner, side);
            m.SetI16(Army.At(side) + Army.Morale, 80);
            Unit(side, 0);
        }
        m.SetI16(Addresses.BattleWords + 2, 1);
        m.SetI16(BattleUnit.At(0) + BattleUnit.Troops, 900);        // A has won
        Relate(0, 1, 3);
        Relate(1, 2, 2);                                          // B's ally
        Game.BattleOverDialog result = game.EndBattle();
        result.Accept();
        var terms = Assert.IsType<Game.SettlementDialog>(result.Next);
        int sum = m.I16(Addresses.TermsSum);
        Assert.True(sum > 0);
        terms.Accept();
        Assert.Equal(after, Relation(0, 1));
        Assert.Equal(fixes == Fixes.None ? 2 : -10, Relation(1, 2));
        Assert.Equal((sum, -sum), (m.I32(Nation.At(0) + Nation.Treasury), m.I32(Nation.At(1) + Nation.Treasury)));
    }

    [Theory]
    [InlineData(Fixes.None, -20, false)]
    [InlineData(Fixes.Resentment, -20, true)]
    public void ResentmentFadesEverywhere(Fixes fixes, short before, bool fades)
    {
        game.Fixes = fixes;
        Relate(10, 12, before);
        Relate(0, 1, before);
        game.EndSeason();
        Assert.Equal(fades, Relation(10, 12) > before);
        Assert.Equal(Relation(10, 12), Relation(12, 10));
        Assert.InRange(Relation(0, 1), before + (fades ? 1 : 2), before + (fades ? 3 : 6));
    }

    [Theory]
    [InlineData(Fixes.None, 8)]
    [InlineData(Fixes.Revival, 29)]
    public void ANationWithCitiesDoesNotRiseAgain(Fixes fixes, short counted)
    {
        game.Fixes = fixes;
        for (int i = 1; i <= 8; i++)            // eight unhappy cities of nation 0 that belong to nation 1
        {
            m.SetI16(City.At(i * 16) + City.Allegiance, 1);
            m.SetI16(City.At(i * 16) + City.Loyalty, 10);
        }
        for (int n = 0; n < Addresses.NationCount; n++)
        {
            int[] cities = [.. Enumerable.Range(0, City.Count).Where(c => c % 16 == n)];
            m.SetI16(Nation.At(n) + Nation.Cities, cities.Length);
            for (int i = 0; i < cities.Length; i++) m.SetI16(Nation.At(n) + Nation.CityList + i * 2, cities[i]);
        }
        m.SetI16(Nation.At(1) + Nation.Unity, -90);
        game.EndSeason();
        Assert.Equal(29, Enumerable.Range(0, City.Count).Count(c => m.I16(City.At(c) + City.Owner) == 1));
        Assert.Equal(counted, m.I16(Nation.At(1) + Nation.Cities));
    }

    [Fact]
    public void AnArmyWithoutStrengthStormsACityInVain()
    {
        m.SetI16(Addresses.ArmyCount, 1);
        m.SetI16(Army.At(0) + Army.Morale, 80);
        Unit(0, 0, troops: 60);
        Assert.Throws<DivideByZeroException>(() => game.AttackCity(0, 1));
        m.SetI16(Army.UnitAt(0, 0) + Engine.Unit.Troops, 60);
        game.Fixes = Fixes.Weakness;
        game.AttackCity(0, 1);
        Assert.Equal((1, 48), (m.I16(City.At(1) + City.Owner), m.I16(City.At(1) + City.Population)));      // the least harm an attack does
    }

    [Fact]
    public void AnArmyWithoutStrengthIsAnEasyTarget()
    {
        game.Fixes = Fixes.Weakness;
        m.SetI16(Addresses.ArmyCount, 2);
        m.SetI16(Army.At(1) + Army.Owner, 1);
        for (int a = 0; a < 2; a++)
        {
            m.SetI16(Army.At(a) + Army.Morale, 80);
            Unit(a, 0, troops: (short)(a == 0 ? 9000 : 60));
        }
        game.AttackArmy(0, 1);
        Assert.Equal((0, -1), (m.I16(Army.At(0) + Army.Owner), m.I16(Army.At(1) + Army.Owner)));
        Unit(0, 0, troops: 60);
        Unit(1, 0, troops: 60);
        m.SetI16(Army.At(1) + Army.Owner, 1);
        game.AttackArmy(0, 1);                                   // neither has any
        Assert.Equal(-1, m.I16(Army.At(0) + Army.Owner));
    }

    [Theory]
    [InlineData(Fixes.None, 1)]
    [InlineData(Fixes.Weakness, -1)]
    public void AWinnerWithoutMenLeavesTheMap(Fixes fixes, short owner)
    {
        game.Fixes = fixes;
        m.SetI16(Addresses.ArmyCount, 2);
        for (int side = 0; side < 2; side++)
        {
            m.SetI16(Army.At(side) + Army.Owner, side);
            Unit(side, 0);
        }
        m.SetI16(Addresses.BattleWords + 2, 1);         // and nobody is left on the battle map
        game.EndBattle().Accept();
        Assert.Equal((-1, owner), (m.I16(Army.At(0) + Army.Owner), m.I16(Army.At(1) + Army.Owner)));
    }

    [Theory]
    [InlineData(Fixes.None, -1)]
    [InlineData(Fixes.Cargo, 0)]
    public void AnArmyLostAtSeaLeavesItsOwnFleet(Fixes fixes, short stillAboard)
    {
        game.Fixes = fixes;
        m.SetI16(Addresses.ArmyCount, 2);
        m.SetI16(Addresses.FleetCount, 3);
        for (int f = 0; f < 3; f++)         // two fleets of nation 1 on one square, each with an army, and a strong one of nation 0 beside them
        {
            m.SetI16(Fleet.At(f) + Fleet.Owner, f < 2 ? 1 : 0);
            m.SetI16(Fleet.At(f) + Fleet.X, f < 2 ? 5 : 6);
            m.SetI16(Fleet.At(f) + Fleet.Y, 5);
            m.SetI16(Fleet.At(f) + Fleet.Countdown, -1);
            m.SetI16(Fleet.At(f) + Fleet.Ships, f < 2 ? 10 : 100);
            m.SetI16(Fleet.At(f) + Fleet.Condition, 100);
            m.SetI16(Fleet.At(f) + Fleet.Army, f < 2 ? f : -1);
        }
        for (int a = 0; a < 2; a++)
        {
            m.SetI16(Army.At(a) + Army.Owner, 1);
            m.SetI16(Army.At(a) + Army.X, 5);
            m.SetI16(Army.At(a) + Army.Y, 5);
            m.SetI16(Army.At(a) + Army.Cell, -1);
            Unit(a, 0);
        }
        game.AttackFleet(2, 1);
        Assert.Equal((-1, stillAboard), (m.I16(Fleet.At(1) + Fleet.Owner), m.I16(Fleet.At(0) + Fleet.Army)));
    }

    [Theory]
    [InlineData(Fixes.None, 2)]
    [InlineData(Fixes.Cargo, 1)]
    public void FleetDamageStopsAfterTheLastEmbarkedUnit(Fixes fixes, int casualtyDraws)
    {
        var draws = new List<int>();
        var battle = new Game(m, new NoGameEvents())
        {
            Fixes = fixes,
            Chance = limit =>
            {
                draws.Add(limit);
                return limit == 3 ? 2 : 0;
            }
        };
        m.SetI16(Addresses.ArmyCount, 1);
        m.SetI16(Addresses.FleetCount, 2);
        for (int f = 0; f < 2; f++)
        {
            m.SetI16(Fleet.At(f) + Fleet.Owner, f);
            m.SetI16(Fleet.At(f) + Fleet.X, 5 + f);
            m.SetI16(Fleet.At(f) + Fleet.Y, 5);
            m.SetI16(Fleet.At(f) + Fleet.Countdown, -1);
            m.SetI16(Fleet.At(f) + Fleet.Ships, f == 0 ? 100 : 95);
            m.SetI16(Fleet.At(f) + Fleet.Condition, 100);
            m.SetI16(Fleet.At(f) + Fleet.Army, f == 0 ? 0 : -1);
        }
        m.SetI16(Army.At(0) + Army.X, 5);
        m.SetI16(Army.At(0) + Army.Y, 5);
        m.SetI16(Army.At(0) + Army.Cell, -1);
        // The last survivor is in slot 2. At 90% damage the fleet's casualty loop allows
        // two removals, but its first draw hits the survivor and clears the cargo.
        Unit(0, 2);

        battle.AttackFleet(0, 1);

        Assert.Equal(0, m.I16(Fleet.At(0) + Fleet.Owner));
        Assert.Equal(-1, m.I16(Fleet.At(0) + Fleet.Army));
        Assert.Equal(-1, m.I16(Army.At(0) + Army.Owner));
        Assert.Equal(3, draws[2 + Army.UnitCount]);
        Assert.Equal(casualtyDraws, draws.Count - (2 + Army.UnitCount));
    }

    [Theory]
    [InlineData(Fixes.None, 2000)]
    [InlineData(Fixes.Recruits, 300)]
    public void ANewRecruitIsTheOneThatGoes(Fixes fixes, short left)
    {
        game.Fixes = fixes;
        int first = Nation.RecruitAt(0, 0);
        m.SetI16(first + Recruit.Troops, 300);
        m.SetI16(first + Recruit.City, 0);
        m.SetI16(City.At(0) + City.Fort, 90);
        m.SetI32(Nation.At(0) + Nation.Treasury, 10000);
        m.SetI16(UnitType.At(1) + UnitType.StandardSize, 10000);
        Game.RecruitsDialog dialog = game.Recruiting();
        dialog.ChooseType(1);
        dialog.RecruitUnit();
        dialog.Disband(new HashSet<int> { 1 });
        Assert.Equal(left, m.I16(first + Recruit.Troops));
    }

    [Theory]
    [InlineData(Fixes.None, 0)]
    [InlineData(Fixes.FleetWarning, 1)]
    public void ADamagedFleetIsReasonEnough(Fixes fixes, int warnings)
    {
        game.Fixes = fixes;
        m.SetU8(Nation.At(0) + Nation.Human, 1);
        m.SetI16(Addresses.FleetCount, 1);
        int fleet = Fleet.At(0);
        foreach (var (field, value) in ((int, int)[])[(Fleet.X, 50), (Fleet.Y, 50), (Fleet.Countdown, -1), (Fleet.Ships, 50), (Fleet.Supplies, 100), (Fleet.Condition, 50), (Fleet.Army, -1), (Fleet.Moves, 25)])
            m.SetI16(fleet + field, value);
        m.SetI16(City.At(0) + City.X, 51);
        m.SetI16(City.At(0) + City.Y, 50);
        m.SetI16(Addresses.Map + 51 * Addresses.MapColumnBytes + 100, MapCode.FirstCity);
        Assert.Equal(warnings, game.EndTurnWarnings().Count);
    }

    [Theory]
    [InlineData(Fixes.None, false)]
    [InlineData(Fixes.Placement, true)]
    public void EveryUnitGetsItsOwnSquare(Fixes fixes, bool apart)
    {
        game.Fixes = fixes;
        m.SetI16(Addresses.ArmyCount, 2);
        m.SetI16(Army.At(1) + Army.Owner, 1);
        m.SetU8(Nation.At(0) + Nation.Human, 1);
        m.SetI16(Addresses.BattleWords + 2, 1);
        Unit(0, 0);
        for (int formation = 0; formation < 20; formation++)
        {
            m.SetU8(Addresses.InBattle, 0);
            m.SetU8(Addresses.BattleFlag, 0);
            m.SetU32(Addresses.RandomSeed, (uint)formation * 77777);
            for (int u = 0; u < 20; u++) Unit(1, u, u < 15 ? 0 : u % 5);
            game.BattleMap().Start();
            var places = Enumerable.Range(20, 20).Select(u => (X: m.I16(BattleUnit.At(u) + BattleUnit.X), Y: m.I16(BattleUnit.At(u) + BattleUnit.Y))).ToArray();
            if (apart)
            {
                Assert.Equal(20, places.Distinct().Count());
                Assert.All(places, p => Assert.True(p.Y is >= 9 and <= 11 && p.X is >= 0 and < 14));
            }
            else if (places.Distinct().Count() < 20) return;
        }
        Assert.True(apart);
    }

    [Fact]
    public void SpellingIsCorrectedOnRequest()
    {
        m.SetI16(Nation.At(2) + Nation.Unity, 0);
        game.ShowNation(0);
        Assert.Contains("conquerred", game.InformationLines[13]);
        game.Fixes = Fixes.Spelling;
        game.ShowNation(0);
        Assert.Contains("conquered by", game.InformationLines[13]);
    }

    /// <summary>Two computer nations: A with the stronger army attacks B.</summary>
    private void TwoArmies()
    {
        m.SetI16(Addresses.ArmyCount, 2);
        for (int side = 0; side < 2; side++)
        {
            m.SetI16(Army.At(side) + Army.Owner, side);
            m.SetI16(Army.At(side) + Army.Morale, 70);
            m.SetI16(Army.At(side) + Army.Cell, -1);
            for (int u = 0; u < 4 - side; u++) Unit(side, u, troops: (short)(900 + u * 10));
        }
        m.SetU32(Addresses.RandomSeed, 5);
    }

    [Fact]
    public void ComputerNationsCanFightOnTheMap()
    {
        TwoArmies();
        byte[] before = m.Image.ToArray();
        game.AttackArmy(0, 1);
        int byStrength = Troops(0);
        Assert.Equal(-1, m.I16(Army.At(1) + Army.Owner));

        // The same battle on the map itself.
        before.CopyTo(m.Image);
        m.SetI16(Addresses.BattleWords + 2, 1);
        game.BattleMap().Start();
        int first = Enumerable.Range(0, 20).Any(u => m.I16(BattleUnit.At(u) + BattleUnit.Troops) > 0) ? 0 : 20;
        int[] left = [.. Enumerable.Range(first, 20).Select(u => (int)m.I16(BattleUnit.At(u) + BattleUnit.Troops)).Where(t => t > 0)];

        before.CopyTo(m.Image);
        game.ComputerBattlesOnMap = true;
        game.AttackArmy(0, 1);
        int winner = first / 20;
        Assert.Equal(-1, m.I16(Army.At(1 - winner) + Army.Owner));
        Assert.Equal(left, Enumerable.Range(0, 20).Select(u => (int)m.I16(Army.UnitAt(winner, u) + Engine.Unit.Troops)).Where(t => t > 0));
        Assert.Equal(73, m.I16(Army.At(winner) + Army.Morale));
        Assert.NotEqual(byStrength, Troops(winner));
        Assert.Equal(0, m.U8(Addresses.InBattle));
        Assert.Equal(before[Addresses.BattleGrid - GameMemory.Start], m.U8(Addresses.BattleGrid));       // nothing of it shows

        int Troops(int a) => Enumerable.Range(0, 20).Sum(u => Math.Max((short)0, m.I16(Army.UnitAt(a, u) + Engine.Unit.Troops)));
    }

    [Fact]
    public void AHumanPlayersBattleStillOpensTheMap()
    {
        TwoArmies();
        m.SetU8(Nation.At(1) + Nation.Human, 1);
        game.ComputerBattlesOnMap = true;
        game.AttackArmy(0, 1);
        Assert.Equal((0, 1), (m.I16(Army.At(0) + Army.Owner), m.I16(Army.At(1) + Army.Owner)));       // the window takes over from here
    }
}
