using OpenIC2.Engine;
using Xunit;

namespace OpenIC2.Tests;

/// <summary>Battles between invented armies. Whether they match the original is for harness/m4.py and harness/m4_recorded.py.</summary>
public class BattleTests
{
    private sealed class Player : IGameEvents
    {
        public bool Over;
        public Action<int>? SoundRequested;
        public Action? ActionCompleted;
        public void PlaySound(int number) => SoundRequested?.Invoke(number);
        public void BattleActionCompleted() => ActionCompleted?.Invoke();
        public void NationEnabled(int nation) { }
        public void NationDisabled(int nation) { }
        public void RefreshWindows() { }
        public void HumanLeaderFalls(int nation) { }
        public void StartBattle() { }
        public void TurnStarts() { }
        public void Pause(int tenths) { }
        public void BattleTurnEnds() { }
        public bool TakeOver() => false;
        public void BattleEnds() => Over = true;
        public void Refuse(string message) { }
        public bool Confirm(string question) => true;
    }

    private readonly GameMemory m = new();
    private readonly Player player = new();
    private readonly Game game;

    /// <summary>Army 0 of nation 0, a human player's, meets army 1 of nation 1.</summary>
    public BattleTests()
    {
        game = new Game(m, player);
        for (int t = 0; t < 5; t++)
        {
            m.SetI16(UnitType.At(t) + UnitType.StandardSize, 1000);
            m.SetI16(UnitType.At(t) + UnitType.Moves, 3);
            m.SetI16(UnitType.At(t) + UnitType.Range, t == UnitType.Archers ? 3 : 1);
            m.SetI16(UnitType.At(t) + UnitType.Shots, t == UnitType.Archers ? 4 : 0);
            m.SetI16(UnitType.At(t) + UnitType.Exposure, 100);
            for (int other = 0; other < 5; other++) m.SetI16(Addresses.Matchups + t * 10 + other * 2, 10);
            for (int group = 0; group < 4; group++) m.SetI16(Addresses.Formations + t * 8 + group * 2, (group + t) % 5);
            m.SetI16(Addresses.ComputerOrder + t * 2, t);
        }
        for (int n = 0; n < 2; n++) m.SetU8(Nation.At(n), (byte)('A' + n));
        m.SetU8(Nation.At(0) + Nation.Human, 1);
        m.SetI16(Addresses.ArmyCount, 2);
        m.SetI16(Addresses.LastNews, -1);
        m.SetI16(Army.At(1) + Army.Owner, 1);
        m.SetI16(Addresses.BattleWords + 2, 1);
    }

    private void AddUnits(int army, int count, int type = 0, short troops = 800)
    {
        for (int u = 0; u < count; u++)
        {
            m.SetI16(Army.UnitAt(army, u) + Unit.Type, type);
            m.SetI16(Army.UnitAt(army, u) + Unit.Troops, troops);
            m.SetI16(Army.UnitAt(army, u) + Unit.Quality, 6);
        }
    }

    private short Get(int unit, int field) => m.I16(BattleUnit.At(unit) + field);

    private (short, short) Place(int unit) => (Get(unit, BattleUnit.X), Get(unit, BattleUnit.Y));

    [Fact]
    public void TheComputerPlacesItsArmyFirstThenThePlayer()
    {
        AddUnits(0, 2);
        AddUnits(1, 2);
        Game.Battle battle = game.BattleMap();
        battle.Start();
        Assert.Equal("A  v  B          A to place units.", battle.Title);
        Assert.InRange(Get(20, BattleUnit.Y), 9, 11);

        battle.Click(0, 0, rightButton: false);
        battle.Click(5, 3, rightButton: false);         // too far ahead
        Assert.Equal((0, 0), Place(0));
        battle.Click(5, 2, rightButton: false);
        Assert.Equal((5, 2), Place(0));
        battle.EndTurn();
        Assert.Equal("A  v  B          A to move units.", battle.Title);
    }

    [Fact]
    public void AUnitWalksAsFarAsItsMovesGo()
    {
        AddUnits(0, 1);
        AddUnits(1, 1);
        Game.Battle battle = game.BattleMap();
        battle.Start();
        battle.EndTurn();
        var steps = new List<(string Event, (short, short) Position)>();
        player.SoundRequested = number =>
        {
            Assert.Equal(1, number);
            steps.Add(("sound", Place(0)));
        };
        player.ActionCompleted = () => steps.Add(("ready to show", Place(0)));
        battle.Click(0, 0, rightButton: false);
        battle.Click(6, 0, rightButton: false);
        Assert.Equal(
            new (string, (short, short))[]
            {
                ("sound", (0, 0)), ("ready to show", (1, 0)),
                ("sound", (1, 0)), ("ready to show", (2, 0)),
                ("sound", (2, 0)), ("ready to show", (3, 0)),
            },
            steps);
        Assert.Equal((3, 0), Place(0));
        Assert.Equal(0, Get(0, BattleUnit.Moves));
    }

    [Fact]
    public void ArchersShootAtWhomTheyCanReach()
    {
        AddUnits(0, 1, UnitType.Archers);
        AddUnits(1, 1);
        Game.Battle battle = game.BattleMap();
        battle.Start();
        battle.EndTurn();
        (short x, short y) = Place(20);
        battle.Click(0, 0, rightButton: false);
        battle.Click(x, y, rightButton: true);
        Assert.Equal(4, Get(0, BattleUnit.Shots));      // out of range

        m.SetI16(Addresses.BattleGrid, Game.Battle.Empty);
        m.SetI16(BattleUnit.At(0) + BattleUnit.X, x);
        m.SetI16(BattleUnit.At(0) + BattleUnit.Y, y - 3);
        var cues = new List<int>();
        player.SoundRequested = cues.Add;
        player.ActionCompleted = () =>
        {
            Assert.Equal(new[] { 3 }, cues);
            Assert.Equal(" SHOOTS AT", battle.Information[4]);
            Assert.Equal(new[] { Place(0), Place(20) }, battle.Fighting);
            cues.Clear();
        };
        battle.Click(x, y, rightButton: true);
        Assert.Empty(cues);
        Assert.Equal((3, 2), (Get(0, BattleUnit.Shots), Get(0, BattleUnit.Moves)));
        Assert.Equal(" SHOOTS AT", battle.Information[4]);
    }

    [Fact]
    public void ABattleLedByTheComputerEndsWithOneArmyGone()
    {
        AddUnits(0, 12);
        AddUnits(1, 3);
        m.SetI16(Army.At(1) + Army.Money, 40);
        Game.Battle battle = game.BattleMap();
        battle.Start();
        battle.LetComputerLead();
        Assert.True(player.Over);
        Assert.Equal(0, m.U8(Addresses.InBattle));
        Game.BattleOverDialog result = game.EndBattle();
        Assert.Equal("A's  army  defeats  B's  army.", result.Figures[0]);
        result.Accept();
        Assert.Equal(-1, m.I16(Army.At(1) + Army.Owner));
        Assert.Equal(40, m.I16(Army.At(0) + Army.Money));
        Assert.InRange(Enumerable.Range(0, 20).Sum(u => m.I16(Army.UnitAt(0, u) + Unit.Troops)), 1, 12 * 800);
    }

    [Fact]
    public void ABattleGoesOnAfterItIsSavedAndLoaded()
    {
        AddUnits(0, 3);
        AddUnits(1, 3);
        game.BattleMap().Start();
        var file = new MemoryStream();
        GameFiles.SaveGame(m, file, new(0, 0, 0, 0));
        file.Position = 0;
        var loaded = new GameMemory();
        GameFiles.LoadGame(loaded, file);
        Assert.Equal(m.At(Addresses.BattleUnits, Addresses.BattleUnitsBytes), loaded.At(Addresses.BattleUnits, Addresses.BattleUnitsBytes));
        Game.Battle battle = new Game(loaded, player).BattleMap();
        battle.Start();
        Assert.EndsWith("A to place units.", battle.Title);
    }

    [Fact]
    public void TwoHumanPlayersSettleASumButStayAtWar()
    {
        m.SetU8(Nation.At(1) + Nation.Human, 1);
        m.SetI16(Nation.At(1) + Nation.Cities, 5);
        game.SetRelation(0, 1, Relation.War);
        AddUnits(0, 3);
        AddUnits(1, 3);
        Game.Battle battle = game.BattleMap();
        battle.Start();
        battle.Surrender();                             // the defender places its units first
        Game.BattleOverDialog result = game.EndBattle();
        result.Accept();
        var terms = Assert.IsType<Game.SettlementDialog>(result.Next);
        terms.Change(large: true, down: false);
        terms.Accept();
        Assert.Equal((100, -100), (m.I32(Nation.At(0) + Nation.Treasury), m.I32(Nation.At(1) + Nation.Treasury)));
        Assert.Equal(Relation.War, m.I16(Nation.At(0) + Nation.Relations + 2));
    }
}
