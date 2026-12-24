using OpenIC2.Engine;
using Xunit;

namespace OpenIC2.Tests;

/// <summary>Orders given in dialogs, on a small invented world. Whether they match the original is for harness/m3_dialogs.py.</summary>
public class DialogTests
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
        public void StartBattle() { }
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
    private readonly MapSelection map = new() { City = -1, Army = -1, Fleet = -1 };

    /// <summary>City 0 at (50, 50) is the capital of nation 0; everything east of x = 50 is sea.</summary>
    public DialogTests()
    {
        game = new Game(m, player);
        for (int x = 0; x < Addresses.MapWidth; x++)
            for (int y = 0; y < Addresses.MapHeight; y++) m.SetI16(Cell(x, y), x > 50 ? 0 : MapCode.FirstLand);
        for (int t = 0; t < 5; t++)
        {
            m.SetI16(UnitType.At(t) + UnitType.StandardSize, 1000);
            m.SetI16(UnitType.At(t) + UnitType.RecruitPrice, 3);
        }
        for (int n = 0; n < Addresses.NationCount; n++)
        {
            m.SetU8(Nation.At(n), (byte)('A' + n));
            m.SetI16(Nation.At(n) + Nation.Unity, 500);
            m.SetI32(Nation.At(n) + Nation.Wealth, 100000);
            for (int c = 0; c < City.Count; c++) m.SetI16(Nation.At(n) + Nation.CityList + c * 2, -1);
        }
        for (int c = 0; c < City.Count; c++) m.SetI16(City.At(c) + City.X, -1);
        m.SetU8(Nation.At(0) + Nation.Human, 1);
        m.SetI32(Treasury, 1000);
        m.SetI16(City.At(0) + City.X, 50);
        m.SetI16(City.At(0) + City.Y, 50);
        m.SetI16(City.At(0) + City.Population, 7);
        m.SetI16(City.At(0) + City.Fort, 80);
        m.SetI16(City.At(0) + City.Supplies, 500);
        m.SetI16(Cell(50, 50), MapCode.FirstCity);
        m.SetI16(Nation.At(0) + Nation.CityList, 0);
    }

    private static int Treasury => Nation.At(0) + Nation.Treasury;

    private static int Cell(int x, int y) => Addresses.Map + x * Addresses.MapColumnBytes + y * 2;

    private int AddArmy(int x, int y, params short[] units)
    {
        int a = m.I16(Addresses.ArmyCount), army = Army.At(a);
        m.SetI16(Addresses.ArmyCount, a + 1);
        m.SetI16(army + Army.X, x);
        m.SetI16(army + Army.Y, y);
        m.SetI16(army + Army.Cell, MapCode.FirstLand);
        for (int u = 0; u < units.Length; u++) m.SetI16(Army.UnitAt(a, u) + Unit.Troops, units[u]);
        m.SetI16(Cell(x, y), MapCode.FirstArmy);
        return a;
    }

    private short Troops(int army, int unit) => m.I16(Army.UnitAt(army, unit) + Unit.Troops);

    [Fact]
    public void FortifyingIsPaidAtOnceAndStopsAtAHundred()
    {
        map.City = 0;
        Game.FortifyDialog dialog = game.Fortify(map)!;
        for (int i = 0; i < 3; i++) dialog.Change(large: true, down: false);
        Assert.Equal(["80 %", "100 %", "140"], dialog.Figures);
        dialog.Accept();
        Assert.True(dialog.Closed);
        Assert.Equal(80 + 2000, m.I16(City.At(0) + City.Fort));
        Assert.Equal(1000 - 140, m.I32(Treasury));
        Assert.Null(game.Fortify(map));
        Assert.Equal("This city is already being fortified.", player.Heard.Single());
    }

    [Fact]
    public void ARecruitJoinsANewArmyOnceItIsReady()
    {
        Game.RecruitsDialog dialog = game.Recruiting();
        dialog.ChooseType(1);
        dialog.ChangeSize(large: true, down: false);
        dialog.RecruitUnit();
        Assert.Equal(1000 - 15, m.I32(Treasury));
        Assert.Equal(1 + 1000 * 1000 / 100000, m.I16(Nation.At(0) + Nation.Mobilization));

        dialog.Mobilise(new HashSet<int> { 0 });
        Assert.Equal(0, m.I16(Addresses.ArmyCount));            // still in training
        m.SetI16(Nation.RecruitAt(0, 0) + Recruit.State, 20);
        dialog.Mobilise(new HashSet<int> { 0 });
        Assert.Equal(1, m.I16(Addresses.ArmyCount));
        Assert.Equal(1000, Troops(0, 0));
        Assert.StartsWith("1st Guards Battalion", game.ChangeUnits(new() { Army = 0, City = -1, Fleet = -1 })!.Lists[0][0]);
        Assert.Empty(dialog.Lists[1]);
    }

    [Fact]
    public void SplittingAnArmyCanBeCalledOff()
    {
        map.Army = AddArmy(20, 20, 600, 700);
        Game.ArmiesDialog dialog = game.SplitArmy(map)!;
        Assert.Equal(2, m.I16(Addresses.ArmyCount));
        dialog.Cancel();
        Assert.Equal(-1, m.I16(Army.At(1) + Army.Owner));       // its record is cleared away later

        dialog = game.SplitArmy(map)!;
        dialog.Transfer(fromFirst: true, new HashSet<int> { 0 });
        dialog.Accept();
        Assert.Equal((700, 0, 600), (Troops(0, 0), Troops(0, 1), Troops(2, 0)));
    }

    [Fact]
    public void AnArmyLeftWithoutUnitsIsGone()
    {
        AddArmy(20, 20, 600);
        map.Army = AddArmy(21, 20, 700);
        m.SetI16(Army.At(map.Army) + Army.Money, 30);
        Game.ArmiesDialog dialog = game.TransferBetweenArmies(map)!;
        dialog.Transfer(fromFirst: true, new HashSet<int> { 0 });
        dialog.Accept();
        Assert.Equal(-1, m.I16(Army.At(1) + Army.Owner));
        Assert.Equal((600, 700), (Troops(0, 0), Troops(0, 1)));
        Assert.Equal(30, m.I16(Army.At(0) + Army.Money));
        Assert.Equal((0, 20), (map.Army, map.X));
    }

    [Fact]
    public void RegularsGoHomeOnlyNearAnOwnCity()
    {
        map.Army = AddArmy(20, 20, 600, 700);
        m.SetI16(Army.UnitAt(map.Army, 1) + Unit.Label, 5);     // a mercenary
        Game.UnitsDialog dialog = game.ChangeUnits(map)!;
        dialog.Disband(new HashSet<int> { 0, 1 });
        Assert.Equal(["Are you sure you want to disband 2 units.", "An army must be near its own city to disband a regular unit."], player.Heard);
        dialog.Accept();
        Assert.Equal((600, 0), (Troops(0, 0), Troops(0, 1)));
    }

    [Fact]
    public void UnitsSplitAndJoinAgain()
    {
        map.Army = AddArmy(20, 20, 900);
        Game.UnitsDialog dialog = game.ChangeUnits(map)!;
        dialog.Split(new HashSet<int> { 0 });
        var split = (Game.SplitDialog)dialog.Child!;
        split.Change(large: true, down: true);
        Assert.Equal(["200", "700"], split.Figures);
        split.Accept();
        Assert.Contains("2nd Foot  Battalion", dialog.Lists[0][1]);
        dialog.Join(new HashSet<int> { 0, 1 });
        dialog.Accept();
        Assert.Equal((900, 0), (Troops(0, 0), Troops(0, 1)));
    }

    [Fact]
    public void AComputerNationDoesNotMakePeaceOnRequest()
    {
        game.SetRelation(0, 1, Relation.War);
        Game.PoliticsDialog dialog = game.Politics();
        dialog.Propose(1, Relation.Peace);
        dialog.Propose(2, Relation.Trade);
        Assert.Equal("B does not want to make peace at this time.", player.Heard.Single());
        dialog.Accept();
        Assert.Equal(Relation.War, m.I16(Nation.At(0) + Nation.Relations + 2));
        Assert.Equal(Relation.Trade, m.I16(Nation.At(2) + Nation.Relations));
    }

    [Fact]
    public void AFleetIsOrderedAtACityByTheSea()
    {
        Game.BuildFleetDialog dialog = game.BuildNewFleet()!;
        dialog.Change(large: true, down: false);
        dialog.Accept();
        Assert.Equal(1, m.I16(Addresses.FleetCount));
        Assert.Equal((10, 24), (m.I16(Fleet.At(0) + Fleet.Ships), m.I16(Fleet.At(0) + Fleet.Countdown)));
        Assert.Equal(900, m.I32(Treasury));
        Assert.Null(game.BuildNewFleet());
        Assert.Equal("You do not have a free coastal city at this time.", player.Heard[^1]);
    }

    [Fact]
    public void AnArmyTakesWhatItCanCarry()
    {
        map.Army = AddArmy(49, 50, 3000);
        Game.SupplyDialog dialog = game.SupplyArmy(map)!;
        dialog.ChangeSupplies(large: true, down: false);
        dialog.ChangeMoney(large: true, down: false);
        Assert.Equal((31, 469), (m.I16(Army.At(0) + Army.Supplies), m.I16(City.At(0) + City.Supplies)));
        Assert.Equal((100, 900), (m.I16(Army.At(0) + Army.Money), m.I32(Treasury)));
    }
}
