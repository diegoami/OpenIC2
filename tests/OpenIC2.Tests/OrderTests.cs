using OpenIC2.Engine;
using Xunit;

namespace OpenIC2.Tests;

/// <summary>Orders on a small invented world of land. Whether they match the original is for harness/m3.py.</summary>
public class OrderTests
{
    private sealed class Player : IGameEvents
    {
        public bool Answer = true;
        public List<string> Heard { get; } = [];
        public void PlaySound(int number) { }
        public void NationEnabled(int nation) { }
        public void NationDisabled(int nation) { }
        public void RefreshWindows() { }
        public void HumanLeaderFalls(int nation) { }
        public void StartBattle() => Heard.Add("battle");
        public void TurnStarts() { }
        public void Pause(int tenths) { }
        public void BattleTurnEnds() { }
        public bool TakeOver() => false;
        public void BattleEnds() { }
        public void Refuse(string message) => Heard.Add(message);
        public bool Confirm(string question)
        {
            Heard.Add(question);
            return Answer;
        }
    }

    private readonly GameMemory m = new();
    private readonly Player player = new();
    private readonly Game game;
    private readonly MapSelection map = new();

    public OrderTests()
    {
        game = new Game(m, player);
        for (int x = 0; x < Addresses.MapWidth; x++)
            for (int y = 0; y < Addresses.MapHeight; y++) m.SetI16(Map(x, y), MapCode.FirstLand);
        for (int code = 0; code <= MapCode.LastLand; code++) m.SetI16(Addresses.MoveCosts + code * 14, 1);
        for (int t = 0; t < 5; t++) m.SetI16(UnitType.At(t) + UnitType.StandardSize, 1000);
        for (int n = 0; n < Addresses.NationCount; n++) m.SetU8(Nation.At(n), (byte)('A' + n));
        for (int c = 0; c < City.Count; c++) m.SetI16(City.At(c) + City.X, -1);
        m.SetU8(Nation.At(0) + Nation.Human, 1);
        m.SetI16(Addresses.SelectedArmy, -1);
        m.SetI16(Addresses.SelectedFleet, -1);
        m.SetI16(Addresses.LastNews, -1);
    }

    private static int Map(int x, int y) => Addresses.Map + x * Addresses.MapColumnBytes + y * 2;

    private int AddArmy(int owner, int x, int y, short troops = 5000, int moves = 10)
    {
        int a = m.I16(Addresses.ArmyCount), army = Army.At(a);
        m.SetI16(Addresses.ArmyCount, a + 1);
        m.SetI16(army + Army.X, x);
        m.SetI16(army + Army.Y, y);
        m.SetI16(army + Army.Owner, owner);
        m.SetI16(army + Army.Moves, moves);
        m.SetI16(army + Army.Cell, MapCode.FirstLand);
        m.SetI16(Army.UnitAt(a, 0) + Unit.Troops, troops);
        m.SetI16(Map(x, y), MapCode.FirstArmy + owner);
        return a;
    }

    private (int, int) Where(int a) => (m.I16(Army.At(a) + Army.X), m.I16(Army.At(a) + Army.Y));

    [Theory]
    [InlineData(60, 53)]
    [InlineData(47, 60)]
    [InlineData(50, 40)]
    public void An_army_walks_as_far_as_its_moves_reach(int x, int y)
    {
        int a = AddArmy(0, 50, 50);
        game.MoveArmy(a, x, y);
        Assert.Equal((x, y), Where(a));
        Assert.Equal(0, m.I16(Army.At(a) + Army.Moves));
        Assert.Equal(MapCode.FirstLand, m.I16(Map(50, 50)));
        Assert.Equal(MapCode.FirstArmy, m.I16(Map(x, y)));
    }

    [Fact]
    public void Orders_that_hang_or_crash_the_original_end()
    {
        int a = AddArmy(0, 50, 1);
        game.MoveArmy(a, 50, 1);
        game.MoveArmy(a, 50, 0);
        Assert.Equal((50, 1), Where(a));
    }

    [Fact]
    public void An_attack_without_a_war_is_the_players_choice()
    {
        AddArmy(0, 50, 50);
        AddArmy(1, 51, 50);
        player.Answer = false;
        game.ClickOnMap(map, 50, 50, false);
        game.ClickOnMap(map, 51, 50, false);
        Assert.Equal(["Are you sure you want to attack this army ?"], player.Heard);
        Assert.Equal(0, m.I16(Nation.At(0) + Nation.Relations + 2));

        player.Answer = true;
        game.ClickOnMap(map, 50, 50, false);
        game.ClickOnMap(map, 51, 50, false);
        Assert.Equal("battle", player.Heard[^1]);
        Assert.Equal(Relation.War, m.I16(Nation.At(0) + Nation.Relations + 2));
    }

    [Fact]
    public void Two_armies_become_one()
    {
        int a = AddArmy(0, 50, 50), b = AddArmy(0, 50, 51, 3000);
        game.ClickOnMap(map, 50, 50, false);
        game.JoinArmies(map);
        Assert.Equal(3000, m.I16(Army.UnitAt(a, 1) + Unit.Troops));
        Assert.Equal(-1, m.I16(Army.At(b) + Army.Owner));
        Assert.Equal(MapCode.FirstLand, m.I16(Map(50, 51)));
        Assert.Empty(player.Heard);
    }

    [Fact]
    public void An_army_far_from_home_cannot_disband()
    {
        int a = AddArmy(0, 50, 50);
        game.ClickOnMap(map, 50, 50, false);
        game.DisbandArmy(map);
        Assert.Equal(["An army must be near its own city to disband."], player.Heard);
        Assert.Equal(0, m.I16(Army.At(a) + Army.Owner));
    }
}
