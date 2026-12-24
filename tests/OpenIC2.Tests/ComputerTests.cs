using OpenIC2.Engine;
using Xunit;

namespace OpenIC2.Tests;

/// <summary>
/// Turns of the computer on an invented world. Whether they match the original is for harness/m5.py and harness/m5_recorded.py.
/// </summary>
public class ComputerTests
{
    private sealed class Player : IGameEvents
    {
        public List<string> Heard { get; } = [];
        public Game? Game { get; set; }
        public void PlaySound(int number) { }
        public void NationEnabled(int nation) { }
        public void NationDisabled(int nation) { }
        public void RefreshWindows() { }
        public void HumanLeaderFalls(int nation)
        {
            Heard.Add($"falls {nation}");
            Game!.LeaveToComputer();
        }
        public void TurnStarts() => Heard.Add(Game!.TurnTitle);
        public void StartBattle() => Game!.OpenBattle();
        public void Pause(int tenths) { }
        public void BattleTurnEnds() { }
        public bool TakeOver() => false;
        public void BattleEnds() { }
        public void Refuse(string message) => Heard.Add(message);
        public bool Confirm(string question) => true;
    }

    private readonly GameMemory m = new();
    private readonly Player player = new();
    private readonly Game game;

    /// <summary>Sixteen nations "A" to "P" on one plain, one city each, 20 squares apart. A has a human player. In the north is a sea.</summary>
    public ComputerTests()
    {
        game = new Game(m, player);
        player.Game = game;
        for (int x = 0; x < Addresses.MapWidth; x++)
            for (int y = 0; y < Addresses.MapHeight; y++) m.SetI16(Cell(x, y), y < 20 ? 0 : MapCode.FirstLand);
        for (int code = 0; code <= MapCode.LastLand; code++) m.SetI16(Addresses.MoveCosts + code * 14, 1);
        for (int t = 0; t < 5; t++)
        {
            m.SetI16(UnitType.At(t) + UnitType.StandardSize, 1000);
            m.SetI16(UnitType.At(t) + UnitType.FieldStrength, 10);
        }
        for (int i = 0; i < Addresses.StormCentreCount * 2; i++) m.SetI16(Addresses.StormCentres + i * 2, 20);
        for (int road = 0; road < 4 * 7 * 8; road++) m.SetI16(Addresses.Roads + road * 2, -1);
        for (int c = 0; c < City.Count; c++)            // the cities that are not needed lie in a corner
        {
            m.SetI16(City.At(c) + City.X, 318);
            m.SetI16(City.At(c) + City.Y, 138);
            m.SetI16(City.At(c) + City.MaxPopulation, 1);
        }
        for (int n = 0; n < Addresses.NationCount; n++)
        {
            int nation = Nation.At(n), city = City.At(n);
            m.SetU8(nation, (byte)('A' + n));
            m.SetU8(nation + Nation.Leader, (byte)('a' + n));
            for (int i = 0; i < Addresses.LeaderNamesPerNation; i++)
                m.SetU8(Addresses.LeaderNames + (n * Addresses.LeaderNamesPerNation + i) * Addresses.LeaderNameBytes, (byte)('a' + i));
            m.SetI16(nation + Nation.Unity, 700);
            m.SetI32(nation + Nation.Wealth, 100000);
            m.SetI32(nation + Nation.Treasury, 500);
            m.SetI16(nation + Nation.Capital, n);
            m.SetI16(nation + Nation.Cities, 1);
            for (int c = 0; c < City.Count; c++) m.SetI16(nation + Nation.CityList + c * 2, c == 0 ? n : -1);
            m.SetI16(city + City.X, 20 + n % 8 * 20);
            m.SetI16(city + City.Y, 40 + n / 8 * 20);
            m.SetI16(city + City.Owner, n);
            m.SetI16(city + City.Population, 50);
            m.SetI16(city + City.MaxPopulation, 50);
            m.SetI16(city + City.Supplies, 300);
            m.SetI16(city + City.Fort, 80);
            m.SetI16(city + City.Loyalty, 90);
            m.SetI16(Cell(20 + n % 8 * 20, 40 + n / 8 * 20), MapCode.FirstCity + n);
            m.SetI16(Addresses.SeatOrder + n * 2, n);
        }
        for (int i = 0; i < Addresses.MercenaryCount; i++) m.SetI16(Addresses.Mercenaries + i * Addresses.MercenaryBytes + 8, -1);
        m.SetU8(Nation.At(0) + Nation.Human, 1);
        m.SetI16(Addresses.LastNews, -1);
        m.SetI16(Addresses.Week, 1);
        m.SetI16(Addresses.Year, 270);
        m.SetU32(Addresses.RandomSeed, 1);
    }

    private static int Cell(int x, int y) => Addresses.Map + x * Addresses.MapColumnBytes + y * 2;

    private int AddArmy(int owner, int x, int y, int units)
    {
        int a = m.I16(Addresses.ArmyCount), army = Army.At(a);
        m.SetI16(Addresses.ArmyCount, a + 1);
        foreach ((int field, int value) in ((int, int)[])[(Army.X, x), (Army.Y, y), (Army.Owner, owner), (Army.Moves, 9), (Army.Cell, MapCode.FirstLand),
            (Army.Supplies, 100), (Army.Money, 100), (Army.Morale, 80)]) m.SetI16(army + field, value);
        for (int u = 0; u < units; u++)
        {
            m.SetI16(Army.UnitAt(a, u) + Unit.Troops, 1000);
            m.SetI16(Army.UnitAt(a, u) + Unit.Quality, 8);
        }
        m.SetI16(Cell(x, y), MapCode.FirstArmy + owner);
        return a;
    }

    [Fact]
    public void AllNationsHaveTheirTurnBeforeThePlayersNext()
    {
        game.EndTurn();
        Assert.Equal(16, player.Heard.Count(line => line.StartsWith("Imperial Conquest 2")));
        Assert.Equal("Imperial Conquest 2    A's turn   (a)", player.Heard.Last(line => line.StartsWith("Imperial Conquest 2")));
        Assert.Equal((0, 0, 3), (m.I16(Addresses.CurrentNation), m.I16(Addresses.CurrentSeat), m.I16(Addresses.Week)));
    }

    [Fact]
    public void ComputerNationsTradeWithEachOther()
    {
        game.EndTurn();
        for (int n = 1; n < Addresses.NationCount; n++)
            Assert.InRange(Enumerable.Range(0, 16).Count(o => m.I16(Nation.At(n) + Nation.Relations + o * 2) == Relation.Trade), 1, 3);
        Assert.Equal(0, Enumerable.Range(0, 16).Count(o => m.I16(Nation.At(0) + Nation.Relations + o * 2) == Relation.Trade));
    }

    [Fact]
    public void AnArmyMarchesOnAnEnemyCity()
    {
        game.SetRelation(1, 2, Relation.War);
        int a = AddArmy(1, 45, 40, units: 15);          // on the way from B (40, 40) to C (60, 40)
        foreach (int field in (int[])[City.Fort, City.Loyalty, City.Population]) m.SetI16(City.At(2) + field, 5);
        m.SetI16(Addresses.CurrentNation, 1);
        game.PlayComputerTurn();
        Assert.InRange(m.I16(Army.At(a) + Army.X), 50, 59);
    }

    [Fact]
    public void AWeakNationInDangerHiresRecruits()
    {
        game.SetRelation(1, 2, Relation.War);
        m.SetI16(Addresses.CurrentNation, 1);
        game.PlayComputerTurn();
        int hired = Enumerable.Range(0, Nation.RecruitCount).Count(i => m.I16(Nation.RecruitAt(1, i) + Recruit.Troops) > 0);
        Assert.InRange(hired, 1, 8);
        Assert.True(m.I16(Nation.At(1) + Nation.Mobilization) > hired);
    }

    [Fact]
    public void AnUnpopularPlayerIsOverthrownAndTheGameEndsWithoutOne()
    {
        m.SetI16(Nation.At(0) + Nation.Unity, 300);
        game.EndTurn();
        Assert.Contains("falls 0", player.Heard);
        Assert.False(game.AnyHuman);
        Assert.Equal(0, m.I16(Addresses.CurrentNation));
    }

    [Fact]
    public void ThePlayerIsRemindedOfHungryArmies()
    {
        Assert.Empty(game.EndTurnWarnings());
        int a = AddArmy(0, 30, 40, units: 5);
        m.SetI16(Army.At(a) + Army.Supplies, 0);
        Assert.Equal(["An army of yours needs supplies."], game.EndTurnWarnings());
        m.SetI16(Army.At(a) + Army.Moves, 3);           // it has marched this turn, so the player knows about it
        Assert.Empty(game.EndTurnWarnings());
    }

    [Theory]
    [InlineData(Fixes.None, 60, true)]
    [InlineData(Fixes.Spending, 60, false)]
    [InlineData(Fixes.Spending, 5000, true)]
    public void MercenariesAreHiredByArmiesThatCanPay(Fixes fixes, int money, bool hired)
    {
        game.Fixes = fixes;
        game.SetRelation(1, 2, Relation.War);
        m.SetI16(UnitType.At(0) + UnitType.Price, 10);
        int a = AddArmy(1, 41, 40, units: 2), offer = Addresses.Mercenaries;
        m.SetI16(Army.At(a) + Army.Money, money);
        m.SetI32(Nation.At(1) + Nation.Treasury, 0);     // or its city would give the army 500 talents first
        foreach (var (field, value) in ((int, int)[])[(0, 40), (2, 40), (4, 1), (6, 0), (8, 4000), (10, 8)]) m.SetI16(offer + field, value);
        m.SetI16(Addresses.CurrentNation, 1);
        game.PlayComputerTurn();
        Assert.Equal(hired, m.I16(offer + 8) < 0);
    }

    [Theory]
    [InlineData(Fixes.None, 0)]
    [InlineData(Fixes.Hunger, 1)]
    public void HungryArmiesThatLoseAMoveAreRecognised(Fixes fixes, int warnings)
    {
        game.Fixes = fixes;
        int a = AddArmy(0, 30, 40, units: 15);
        m.SetI16(Army.At(a) + Army.Supplies, 14);       // nine tons for every ten thousand men: one move less
        m.SetI16(Army.At(a) + Army.Moves, 9);
        Assert.Equal(warnings, game.EndTurnWarnings().Count);
    }

    [Fact]
    public void AWatchedGameWithAllFixesGoesOn()
    {
        game.Fixes = Fixes.All;
        m.SetU8(Nation.At(0) + Nation.Human, 0);
        for (int i = 0; i < 48; i++) game.PlayRound();         // two years
        Assert.Equal(268, m.I16(Addresses.Year));
    }

    [Fact]
    public void AWatchedGameGoesOnWithoutPlayers()
    {
        m.SetU8(Nation.At(0) + Nation.Human, 0);
        for (int i = 0; i < 12; i++) game.PlayRound();
        Assert.Equal((1, 270, 2), (m.I16(Addresses.Week), m.I16(Addresses.Year), m.I16(Addresses.Season)));
        Assert.InRange(m.I16(Addresses.ArmyCount), 0, 200);
    }
}
