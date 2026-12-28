using OpenIC2.Engine;
using OpenIC2.Strategy;

namespace OpenIC2.Trial;

/// <summary>A game with the strategist in the player's place and nothing to look at.</summary>
public sealed class Table : IGameEvents, IStage
{
    private readonly GameMemory m = new();
    private readonly Game game;
    private readonly bool map;
    private Game.Battle? battle;
    private bool battleOver;

    /// <param name="map">Battles on the battle map, as the original has them for a player. Otherwise by the formula for computer nations.</param>
    public Table(byte[] data, uint seed, int nation, bool map, bool othersOnMap, Manner manner, Fixes fixes = Fixes.None)
    {
        this.map = map;
        game = new Game(m, this) { ComputerBattlesOnMap = othersOnMap, Fixes = fixes };
        GameFiles.LoadData(m, new MemoryStream(data));
        m.SetU32(Addresses.RandomSeed, seed);
        game.InitialiseNewGame(600, 0);
        m.SetU8(Nation.At(nation) + Nation.Human, 1);
        game.Play();
        Pilot = new Autopilot(m, game, nation, new MapSelection(), this, manner);
    }

    public Autopilot Pilot { get; } = null!;        // the computer nations before the player's first turn come earlier

    /// <summary>A record to play again, instead of the strategist and its general.</summary>
    public Replay? Script { get; set; }

    /// <summary>Told of the answer to every offer of peace after a battle.</summary>
    public Action<bool>? Answered { get; set; }

    /// <summary>What the original says at the end of the game.</summary>
    public string End { get; private set; } = "";

    /// <summary>The turn in which that was. Other nations can still move on to the next.</summary>
    public int? EndTurnNumber { get; private set; }

    /// <summary>Also to be called once before the first turn: an enemy can attack before it.</summary>
    public void Fight()
    {
        while (battle is not null)
        {
            if (Script is null) Pilot.Lead(battle, () => battleOver, () => { });
            else Script.Lead(battle, () => battleOver);
            (battle, battleOver) = (null, false);
            Game.BattleOverDialog result = game.EndBattle();
            Pilot.Fought();
            result.Accept();
            if (result.Next is Game.PeaceOfferDialog offer)
            {
                bool yes = Script?.Accepts() ?? Pilot.Accepts(offer);
                Answered?.Invoke(yes);
                if (yes) offer.Accept();
                else offer.Cancel();
            }
            if (!Pilot.Seat.Over && m.U8(Nation.At(m.I16(Addresses.CurrentNation)) + Nation.Human) == 0) game.Play();
        }
    }

    public void EndTurn()
    {
        game.EndTurn();
        Fight();
    }

    public void WentBack() => (battle, battleOver) = (null, false);
    public void BeforeOrder() { }
    public void Chosen(int x, int y) { }

    public void StartBattle()
    {
        if (map)
        {
            battle = game.BattleMap();
            battleOver = false;
            battle.Start();
            return;
        }
        (int a, int d) = (m.I16(Addresses.BattleWords), m.I16(Addresses.BattleWords + 2));
        int human = Nation.At(Pilot.Seat.Me) + Nation.Human;
        m.SetU8(human, 0);
        game.AttackArmy(a, d);
        m.SetU8(human, 1);
        Pilot.Seat.Fought(m.I16(Army.At(a) + Army.Owner) == Pilot.Seat.Me || m.I16(Army.At(d) + Army.Owner) == Pilot.Seat.Me);
    }

    public void BattleEnds() => battleOver = true;

    public void HumanLeaderFalls(int nation)
    {
        End = game.FallenLeaderReport()[1];
        EndTurnNumber ??= Pilot?.Seat.Turn;
        game.LeaveToComputer();
    }

    public void Refuse(string message) => Pilot?.Seat.Refuse(message);
    public bool Confirm(string question) => true;
    public void PlaySound(int number) { }
    public void NationEnabled(int nation) { }
    public void NationDisabled(int nation) { }
    public void RefreshWindows() { }
    public void TurnStarts() { }
    public void Pause(int tenths) { }
    public void BattleTurnEnds() { }
    public bool TakeOver() => false;
}
