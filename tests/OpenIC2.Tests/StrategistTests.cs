using OpenIC2.Engine;
using OpenIC2.Strategy;
using Xunit;

namespace OpenIC2.Tests;

/// <summary>The strategist's general and what it is allowed to see, in an invented world. Whole games are played by src/OpenIC2.Trial and src/OpenIC2.AppCheck.</summary>
public class StrategistTests
{
    private sealed class Events : IGameEvents, IStage
    {
        public bool Over;
        public void BattleEnds() => Over = true;
        public void PlaySound(int number) { }
        public void NationEnabled(int nation) { }
        public void NationDisabled(int nation) { }
        public void RefreshWindows() { }
        public void HumanLeaderFalls(int nation) { }
        public void TurnStarts() { }
        public void StartBattle() { }
        public void Pause(int tenths) { }
        public void BattleTurnEnds() { }
        public bool TakeOver() => false;
        public void Refuse(string message) { }
        public bool Confirm(string question) => true;
        public void BeforeOrder() { }
        public void Chosen(int x, int y) { }
        public void EndTurn() { }
        public void Fight() { }
        public void WentBack() { }
    }

    private readonly GameMemory m = new();
    private readonly Events events = new();
    private readonly Game game;

    public StrategistTests()
    {
        game = new Game(m, events);
        for (int t = 0; t < 5; t++)
        {
            foreach (var (field, value) in ((int, int)[])[(UnitType.StandardSize, 3000), (UnitType.Moves, 3), (UnitType.Range, t == 2 ? 2 : 1), (UnitType.Shots, t == 2 ? 9 : 0), (UnitType.Exposure, 100), (UnitType.FieldStrength, 100)])
                m.SetI16(UnitType.At(t) + field, value);
            for (int other = 0; other < 5; other++) m.SetI16(Addresses.Matchups + t * 10 + other * 2, 10);
            for (int group = 0; group < 4; group++) m.SetI16(Addresses.Formations + t * 8 + group * 2, ((int[])[0, 1, 3, 4])[(group + t) % 4]);
        }
        for (int n = 0; n < Addresses.NationCount; n++)
        {
            m.SetU8(Nation.At(n), (byte)('A' + n));
            m.SetI16(Nation.At(n) + Nation.Unity, 612);
            m.SetI32(Nation.At(n) + Nation.Wealth, 1_000_000);
        }
        for (int c = 0; c < City.Count; c++)
        {
            m.SetU8(City.At(c), (byte)('a' + c % 26));
            m.SetI16(City.At(c) + City.Owner, c % 16);
            m.SetI16(City.At(c) + City.Loyalty, 73);
            m.SetI16(City.At(c) + City.Supplies, 400);
            m.SetI16(City.At(c) + City.MaxPopulation, 50);
        }
        m.SetU8(Nation.At(0) + Nation.Human, 1);
        m.SetI16(Addresses.ArmyCount, 2);
        for (int side = 0; side < 2; side++)
        {
            m.SetI16(Army.At(side) + Army.Owner, side);
            m.SetI16(Army.At(side) + Army.Morale, 58);
            m.SetI16(Army.At(side) + Army.Moves, 5);
            for (int u = 0; u < 4; u++)
            {
                m.SetI16(Army.UnitAt(side, u) + Unit.Type, u == 3 ? 2 : 1);
                m.SetI16(Army.UnitAt(side, u) + Unit.Troops, side == 0 ? 3000 : 2000);
                m.SetI16(Army.UnitAt(side, u) + Unit.Quality, 9);
            }
        }
        m.SetU32(Addresses.RandomSeed, 7);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AGeneralLeadsABattleToItsEnd(bool third)
    {
        m.SetI16(Addresses.BattleWords + 2, 1);
        Game.Battle battle = game.BattleMap();
        battle.Start();
        var general = new Focus(m, third);
        int shown = 0;
        for (int turn = 0; turn < 200 && !events.Over; turn++) general.PlayTurn(battle, () => events.Over, () => shown++);
        Assert.True(events.Over);
        Assert.Equal(general.Orders, shown);
        Assert.True(shown > 10);
        Assert.Contains(Enumerable.Range(0, 20), u => m.I16(BattleUnit.At(u) + BattleUnit.Troops) > 0);        // half as many men again: it wins
    }

    [Fact]
    public void TryingPlansChangesNothing()
    {
        // The same battle twice: planning draws no random numbers of the game's.
        m.SetI16(Addresses.BattleWords + 2, 1);
        byte[] start = m.Image.ToArray();
        byte[] Fight()
        {
            start.CopyTo(m.Image);
            events.Over = false;
            Game.Battle battle = game.BattleMap();
            battle.Start();
            var general = new Focus(m, third: true);
            for (int turn = 0; turn < 200 && !events.Over; turn++) general.PlayTurn(battle, () => events.Over, () => { });
            return m.Image.ToArray();
        }
        Assert.Equal(Fight(), Fight());
        var chance = new Game(m, events) { Chance = limit => limit / 2 };
        uint seed = m.U32(Addresses.RandomSeed);
        m.SetU8(Addresses.InBattle, 0);
        chance.BattleMap().Start();
        Assert.Equal(seed, m.U32(Addresses.RandomSeed));
    }

    [Fact]
    public void ItSeesWhatAPlayerSees()
    {
        var seat = new PlayerSeat(m, game, 0, new MapSelection(), events);
        ArmyRow own = seat.Armies("", null)[0], other = seat.Armies("", null)[1];
        Assert.Equal((5, 57, 4), (own.Moves, own.Morale, own.Units));                     // the original has one word for 55 to 58
        Assert.Equal((0, PlayerSeat.Guess.Morale, 8000), (other.Moves, other.Morale, other.Troops));
        Assert.All(seat.Force("", other.Id)!.Units, u => Assert.Equal(PlayerSeat.Guess.Quality, u.Quality));
        Assert.Null(seat.Force("", other.Id)!.Moves);
        Assert.All(seat.Force("", own.Id)!.Units, u => Assert.Equal(9, u.Quality));
        Assert.Equal(650, seat.Unity);
        string[] mine = seat.CityTable("", new CityQuery()).Rows![0].Split(','), foreign = seat.CityTable("", new CityQuery()).Rows![1].Split(',');
        Assert.Equal(("75", "400"), (mine[6], mine[7]));
        Assert.Equal(("75", PlayerSeat.Guess.CitySupplies.ToString()), (foreign[6], foreign[7]));

        var exact = new PlayerSeat(m, game, 0, new MapSelection(), events) { Exact = true };
        Assert.Equal((58, 612), (exact.Armies("", null)[1].Morale, exact.Unity));
    }
}
