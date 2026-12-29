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
    public void ABattleThatNoClickCanEndGoesToTheComputerGeneral()
    {
        // The last enemy stands on the square of an own unit, as can happen on the original's map: a click there finds the own one.
        m.SetI16(Addresses.BattleWords, 1);
        var pilot = new Autopilot(m, game, 0, new MapSelection(), events, new Manner());
        Game.Battle battle = game.BattleMap();
        battle.Start();
        pilot.General!.PlayTurn(battle, () => events.Over, () => { });
        int Square(int u) => Addresses.BattleGrid + m.I16(BattleUnit.At(u) + BattleUnit.X) * 24 + m.I16(BattleUnit.At(u) + BattleUnit.Y) * 2;
        for (int u = 0; u < 4; u++)
        {
            m.SetI16(Square(u), Game.Battle.Empty);
            if (u > 0) m.SetI16(BattleUnit.At(u) + BattleUnit.Troops, 0);
        }
        foreach (int field in (int[])[BattleUnit.X, BattleUnit.Y]) m.SetI16(BattleUnit.At(0) + field, m.I16(BattleUnit.At(20) + field));
        m.SetI16(BattleUnit.At(0) + BattleUnit.Type, 0);
        m.SetI16(UnitType.At(0) + UnitType.Moves, 0);           // and it stays there
        byte[] start = m.Image.ToArray();
        for (int turn = 0; turn < 200; turn++) pilot.General.PlayTurn(battle, () => events.Over, () => { });
        Assert.False(events.Over);

        start.CopyTo(m.Image);
        int relieved = 0;
        pilot.Relieved = () => relieved++;
        pilot.Lead(battle, () => events.Over, () => { });
        Assert.True(events.Over);
        Assert.Equal(1, relieved);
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

    /// <summary>A plain with all cities in rows, and only the two armies of the constructor, now at war.</summary>
    private void OpenCountry()
    {
        for (int code = MapCode.FirstLand; code <= MapCode.LastLand; code++) m.SetI16(Addresses.MoveCosts + code * 14, 1);
        for (int x = 0; x < Addresses.MapWidth; x++)
            for (int y = 0; y < Addresses.MapHeight; y++) m.SetI16(Addresses.Map + x * Addresses.MapColumnBytes + y * 2, MapCode.FirstLand);
        for (int c = 0; c < City.Count; c++)
        {
            (int x, int y) = (3 + c % 40 * 6, 3 + c / 40 * 9);
            m.SetI16(City.At(c) + City.X, x);
            m.SetI16(City.At(c) + City.Y, y);
            m.SetI16(City.At(c) + City.Fort, 100);
            m.SetI16(City.At(c) + City.Population, 20);
            m.SetI16(Addresses.Map + x * Addresses.MapColumnBytes + y * 2, MapCode.FirstCity);
        }
        for (int n = 0; n < Addresses.NationCount; n++) m.SetI16(Nation.At(n) + Nation.Capital, n);
        m.SetI16(Nation.At(0) + Nation.Relations + 2, Relation.War);
        m.SetI16(Nation.At(1) + Nation.Relations, Relation.War);
        for (int side = 0; side < 2; side++) Put(side, 30 + 20 * side, 7);
    }

    private void Put(int army, int x, int y)
    {
        m.SetI16(Army.At(army) + Army.X, x);
        m.SetI16(Army.At(army) + Army.Y, y);
        m.SetI16(Army.At(army) + Army.Cell, MapCode.FirstLand);
        m.SetI16(Addresses.Map + x * Addresses.MapColumnBytes + y * 2, MapCode.FirstArmy + army);
    }

    [Theory]
    [InlineData(true, 20_000, 210)]
    [InlineData(true, -1_000_000, 0)]
    [InlineData(false, 20_000, 0)]
    public void TheCouncilWeighsPayAheadAgainstAvailableCredit(bool council, int treasury, int purse)
    {
        OpenCountry();
        Put(0, 4, 3);
        m.SetI16(Addresses.Year, 270);
        m.SetI16(Addresses.Week, 1);
        m.SetI16(Nation.At(0) + Nation.Mobilization, 100);
        m.SetI32(Nation.At(0) + Nation.Treasury, treasury);
        m.SetI16(Army.At(0) + Army.Moves, 0);
        m.SetI16(Army.At(0) + Army.Supplies, 100);
        for (int u = 0; u < 4; u++) m.SetI16(Army.UnitAt(0, u) + Unit.Label, 1);

        var pilot = new Autopilot(m, game, 0, new MapSelection(), events, new Manner(Council: council));
        pilot.PlayTurn();

        Assert.Equal(purse, m.I16(Army.At(0) + Army.Money)); // 209 talents requested, 210 moved in the dialog.
    }

    [Theory]
    [InlineData(false, 8)]
    [InlineData(true, 8)]
    [InlineData(false, 30)]
    public void AnArmyThatWaitsForRecruitsGivesWayToAStrongerEnemy(bool peace, int distance)
    {
        OpenCountry();
        m.SetI16(Nation.At(0) + Nation.Mobilization, 100);                // nobody else is recruited
        // One ready recruit becomes an army with a name of the strategist's, as in a game. Five more are still in training.
        for (int i = 0; i < 6; i++)
        {
            int r = Nation.RecruitAt(0, i);
            m.SetI16(r + Recruit.City, 0);
            m.SetI16(r + Recruit.Type, 1);
            m.SetI16(r + Recruit.Troops, 1000);
            m.SetI16(r + Recruit.State, i == 0 ? 16 : 12);
        }
        m.SetI16(Army.At(0) + Army.Owner, -1);
        m.SetI16(Addresses.Map + 30 * Addresses.MapColumnBytes + 7 * 2, MapCode.FirstLand);
        var pilot = new Autopilot(m, game, 0, new MapSelection(), events, new Manner());
        Assert.True(pilot.Seat.Order("mobilize", new() { ["slot"] = 0, ["new_army_id"] = "s1" }).Accepted);
        ArmyRow recruit = pilot.Seat.Armies("", null).Single(a => a.Id == "s1");
        int number = Enumerable.Range(0, m.I16(Addresses.ArmyCount)).First(a => m.I16(Army.At(a) + Army.Owner) == 0);
        m.SetI16(Army.At(number) + Army.Moves, 6);
        m.SetI16(Army.At(number) + Army.Supplies, 10);
        m.SetI16(Addresses.Map + 50 * Addresses.MapColumnBytes + 7 * 2, MapCode.FirstLand);
        for (int u = 0; u < 10; u++)
        {
            m.SetI16(Army.UnitAt(1, u) + Unit.Type, 1);
            m.SetI16(Army.UnitAt(1, u) + Unit.Troops, 6000);
            m.SetI16(Army.UnitAt(1, u) + Unit.Quality, 6);
        }
        Put(1, recruit.X + distance, recruit.Y);
        if (peace)
        {
            m.SetI16(Nation.At(0) + Nation.Relations + 2, Relation.Peace);
            m.SetI16(Nation.At(1) + Nation.Relations, Relation.Peace);
        }
        var said = new StringWriter();
        pilot.Reasons = said;
        pilot.PlayTurn();
        ArmyRow now = pilot.Seat.Armies("", null).Single(a => a.Id == "s1"), enemy = pilot.Seat.Armies("", null).Single(a => a.Nation != now.Nation);
        int Gap(ArmyRow a) => Math.Max(Math.Abs(a.X - enemy.X), Math.Abs(a.Y - enemy.Y));
        if (!peace && distance == 8) Assert.True(Gap(now) > Gap(recruit), $"{recruit} {now} {said}");
        else Assert.Equal((recruit.X, recruit.Y), (now.X, now.Y));
    }

    [Fact]
    public void ArmiesExchangeUnitsThroughTheOriginalsDialog()
    {
        OpenCountry();
        m.SetI16(Army.At(1) + Army.Owner, 0);
        m.SetI16(Addresses.Map + 50 * Addresses.MapColumnBytes + 7 * 2, MapCode.FirstLand);
        Put(1, 31, 7);
        var seat = new PlayerSeat(m, game, 0, new MapSelection(), events);
        string[] ids = [.. seat.Armies("", null).Select(a => a.Id)];
        int[] Men(string id) => [.. seat.Force("", id)!.Units.Select(u => u.Troops)];
        // The numbers in the steps are those before the first step.
        Assert.True(seat.Order("army-transfer", new() { ["army_id"] = ids[0], ["partner_army_id"] = ids[1], ["unit_steps"] = new System.Text.Json.Nodes.JsonArray("a0:b", "b1:a", "a3:b") }).Accepted);
        Assert.Equal([3000, 3000, 2000], Men(ids[0]));
        Assert.Equal([2000, 2000, 2000, 3000, 3000], Men(ids[1]));
        Assert.Equal((0, 0), (seat.Armies("", null)[0].Moves, seat.Armies("", null)[1].Moves));           // who takes in units has no moves left
        Assert.True(seat.Order("army-transfer", new() { ["army_id"] = ids[1], ["partner_army_id"] = ids[0], ["units"] = new System.Text.Json.Nodes.JsonArray(4) }).Accepted);
        Assert.Equal([3000, 3000, 2000, 3000], Men(ids[0]));

        // A step too far changes nothing at all: 20 units, or 100,000 men.
        for (int u = 0; u < 20; u++)
        {
            m.SetI16(Army.UnitAt(1, u) + Unit.Troops, 1000);
            m.SetI16(Army.UnitAt(1, u) + Unit.Type, 1);
        }
        byte[] before = m.At(Addresses.Armies, Addresses.ArmyBytes * 2).ToArray();
        Assert.False(seat.Order("army-transfer", new() { ["army_id"] = ids[0], ["partner_army_id"] = ids[1], ["unit_steps"] = new System.Text.Json.Nodes.JsonArray("a0:b", "b1:a") }).Accepted);
        Assert.Equal(before, m.At(Addresses.Armies, Addresses.ArmyBytes * 2).ToArray());
    }

    [Fact]
    public void TheForecastIsTheOtherProjects()
    {
        var army = new ForceView(60, null, [new("heavy_infantry", 4000, 5, false), new("archers", 2000, 6, false)]);
        FocusForecast attack = FocusForecast.Estimate(army, army, attack: true, focusV3: true);
        Assert.Equal((0.59238269, 0.28473694, 0.13168020), (Math.Round(attack.Win, 8), Math.Round(attack.OwnRetained, 8), Math.Round(attack.EnemyRetained, 8)));
        Assert.Equal(0.5757484, FocusForecast.Estimate(army, army, attack: false, focusV3: true).Win, 7);
        Assert.False(attack.CanAttack(urgent: false, precious: false));
        Assert.True(attack.CanAttack(urgent: true, precious: false));
        Assert.False(attack.CanAttack(urgent: true, precious: false, guard: 0.5));                       // more caution asks for better odds
    }

    [Fact]
    public void APlayersArmyGetsNothingExtra()
    {
        m.SetI16(Addresses.BattleWords + 2, 1);
        m.SetI16(Army.UnitAt(0, 3) + Unit.Troops, 9000);
        game.BattleMap().Start();
        Assert.Equal((58, 61), (m.I16(Army.At(0) + Army.Morale), m.I16(Army.At(1) + Army.Morale)));
        Assert.Equal([3000, 3000, 3000, 9000], Enumerable.Range(0, 4).Select(u => (int)m.I16(BattleUnit.At(u) + BattleUnit.Troops)));      // not sorted by strength
    }
}
