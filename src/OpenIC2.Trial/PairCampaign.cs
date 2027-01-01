using OpenIC2.Engine;
using OpenIC2.Strategy;

namespace OpenIC2.Trial;

/// <summary>Two strategists at the same table, each acting through its own player seat.</summary>
internal sealed class PairCampaign : IGameEvents, IStage
{
    private readonly GameMemory memory = new();
    private readonly Game game;
    private readonly Dictionary<int, Autopilot> pilots;
    private readonly Dictionary<int, Outcome> ended = [];
    private readonly Dictionary<int, int> peaks;
    private Replay? script;
    private Game.Battle? battle;
    private bool battleOver;

    private PairCampaign(byte[] data, PairScenario scenario, uint seed, Manner manner, Fixes fixes, bool jointAlliance)
    {
        game = new Game(memory, this) { Fixes = fixes };
        GameFiles.LoadData(memory, new MemoryStream(data));
        memory.SetU32(Addresses.RandomSeed, seed);
        game.InitialiseNewGame(600, 0);
        scenario.Prepare(memory, game, jointAlliance);
        pilots = new[] { scenario.First, scenario.Second }.ToDictionary(n => n,
            n => new Autopilot(memory, game, n, new MapSelection(), this, manner));
        peaks = pilots.ToDictionary(pair => pair.Key, pair => pair.Value.Seat.Holds(pair.Key));
    }

    private int Current => memory.I16(Addresses.CurrentNation);
    private int BattleNation => memory.I16(Addresses.BattleNation);
    private bool Won => ended.Values.Any(result => result.Result == "WON");

    private sealed record Outcome(string Nation, string Result, int Turn, int Cities, int Peak, string Reason)
    {
        public override string ToString() => $"{Nation} {Result} turn {Turn} cities {Cities} peak {Peak} | {Reason}";
    }

    public static void Openings(byte[] data)
    {
        var memory = new GameMemory();
        GameFiles.LoadData(memory, new MemoryStream(data));
        var game = new Game(memory, new NoGameEvents());
        foreach (PairScenario scenario in PairScenario.All)
        {
            short relation = scenario.StartingRelation(memory);
            Console.WriteLine($"{scenario.Id} starts at {RelationName(relation)} in the campaign data");
        }
        int illyria = PairScenario.All.Single(pair => pair.Id == "illyria-greece").First;
        short RelationTo(int nation) => memory.I16(Nation.At(illyria) + Nation.Relations + nation * 2);
        Console.WriteLine("Illyria's initial relations: " + string.Join(", ",
            Enumerable.Range(0, Addresses.NationCount).Where(n => n != illyria && memory.I16(Nation.At(n) + Nation.Unity) > 0)
                .Select(n => $"{game.NationNameOf(n)} {RelationName(RelationTo(n))}")));

        static string RelationName(short relation) => relation switch
        {
            Relation.War => "war",
            Relation.Alliance => "alliance",
            Relation.Trade => "trade",
            Relation.Peace => "peace",
            _ => "cooldown",
        };
    }

    public static void Run(byte[] data, PairScenario scenario, uint seed, Manner manner, Fixes fixes, int rounds, bool verify, bool jointAlliance)
    {
        if (verify && manner.General == 0) throw new ArgumentException("Pair replay requires a Focus general.");
        var campaign = new PairCampaign(data, scenario, seed, manner, fixes, jointAlliance);
        Replay? record = verify ? new() : null;
        if (record is not null)
        {
            foreach (Autopilot pilot in campaign.pilots.Values) record.RecordPilot(pilot);
            campaign.Answered = record.Answer;
        }
        Outcome[] outcomes = campaign.Play(rounds, record);
        if (record is not null)
        {
            var replay = new PairCampaign(data, scenario, seed, manner, fixes, jointAlliance) { script = record };
            if (!outcomes.SequenceEqual(replay.Play(rounds, null)) || record.HasMore)
                throw new InvalidDataException("Campaign replay did not reach the same ending.");
        }
        Console.WriteLine($"{scenario.Id} {seed} {manner.Arm} {(manner.Careful ? "careful" : "standard")}{(jointAlliance ? " joint-alliance" : "")}");
        foreach (Outcome outcome in outcomes) Console.WriteLine($"    {outcome}");
        if (record is not null) Console.WriteLine($"    replay matched {record.Turns - 1} seat turns and the opening");
    }

    private Action<bool>? Answered { get; set; }

    private Outcome[] Play(int rounds, Replay? record)
    {
        Autopilot[] seats = [.. pilots.Values];
        seats[0].Seat.TrackForeignTurn(() => seats[1].Seat.TrackForeignTurn(() =>
        {
            if (pilots.ContainsKey(Current)) game.StartHumanTurn();
            else game.Play();
            Fight();
        }));
        Mark();
        while (game.AnyHuman && !Won)
        {
            Autopilot active = pilots[Current];
            PlayerSeat seat = active.Seat;
            if (seat.Turn >= rounds) break;
            PlayerSeat partner = seats.Single(pilot => pilot != active).Seat;
            partner.TrackForeignTurn(() =>
            {
                if (script is not null) script.PlaySeatTurn(seat);
                else
                {
                    active.PlayTurn();
                    if (!seat.Over) seat.EndTurn();
                }
            });
            Mark();
        }
        return [.. seats.Select(pilot =>
        {
            PlayerSeat seat = pilot.Seat;
            return ended.TryGetValue(seat.Me, out Outcome? result) ? result : Snapshot(seat, "stopped", "");
        })];

        void Mark()
        {
            if (memory.JointAlliance is { } pair && seats.All(pilot => !pilot.Seat.Over)
                && pair.StartingRelation(memory) != Relation.Alliance)
                throw new InvalidDataException("The joint alliance ended while both players still held their seats.");
            foreach (Autopilot pilot in seats)
            {
                PlayerSeat seat = pilot.Seat;
                peaks[seat.Me] = Math.Max(peaks[seat.Me], seat.Holds(seat.Me));
            }
            record?.TurnOver(memory);
            script?.Checkpoint(memory);
        }
    }

    private Outcome Snapshot(PlayerSeat seat, string result, string reason)
    {
        int cities = seat.Holds(seat.Me);
        return new(seat.NationId, result, seat.Turn, cities, Math.Max(peaks[seat.Me], cities), reason);
    }

    public void StartBattle()
    {
        battle = game.BattleMap();
        battleOver = false;
        battle.Start();
    }

    public void BattleEnds() => battleOver = true;

    public void Fight()
    {
        while (battle is not null)
        {
            while (!battleOver)
            {
                int nation = BattleNation;
                bool Done() => battleOver || BattleNation != nation;
                if (script is null) pilots[nation].Lead(battle, Done, () => { });
                else script.Lead(battle, Done);
            }
            (battle, battleOver) = (null, false);
            Game.BattleOverDialog result = game.EndBattle();
            int winner = memory.I16(Addresses.ResultWinnerNation), loser = memory.I16(Addresses.ResultLoserNation);
            if (pilots.TryGetValue(winner, out Autopilot? victor) && !victor.Seat.Over) victor.Fought();
            if (pilots.TryGetValue(loser, out Autopilot? defeated) && !defeated.Seat.Over) defeated.Fought();
            result.Accept();
            if (result.Next is Game.PeaceOfferDialog offer)
            {
                Autopilot human = (victor is not null && !victor.Seat.Over ? victor : defeated)!;
                bool yes = script?.Accepts() ?? human.Accepts(offer);
                Answered?.Invoke(yes);
                if (yes) offer.Accept();
                else offer.Cancel();
            }
            else if (result.Next is Game.SettlementDialog settlement) settlement.Cancel();
            if (game.AnyHuman && !Won && memory.U8(Nation.At(Current) + Nation.Human) == 0) game.Play();
        }
    }

    public void EndTurn()
    {
        PlayerSeat seat = pilots[Current].Seat;
        peaks[seat.Me] = Math.Max(peaks[seat.Me], seat.Holds(seat.Me));
        game.EndTurn();
        Fight();
    }

    public void HumanLeaderFalls(int nation)
    {
        PlayerSeat seat = pilots[nation].Seat;
        string reason = game.FallenLeaderReport()[1];
        string result = reason.Contains("Mediterranean", StringComparison.Ordinal) ? "WON"
            : reason.Contains("20 years", StringComparison.Ordinal) ? "time" : "lost";
        ended[nation] = Snapshot(seat, result, reason);
        game.LeaveToComputer();
    }

    public void WentBack() => (battle, battleOver) = (null, false);
    public void BeforeOrder() { }
    public void Chosen(int x, int y) { }
    public void Refuse(string message) => pilots.GetValueOrDefault(Current)?.Seat.Refuse(message);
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
