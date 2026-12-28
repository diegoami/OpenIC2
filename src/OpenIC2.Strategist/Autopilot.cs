using OpenIC2.Engine;

namespace OpenIC2.Strategy;

/// <summary>How the strategist plays.</summary>
/// <param name="Careful">Borrows less and fights only where the odds are clear.</param>
/// <param name="General">3 or 2 for a version of Focus, or 0 for the original's computer general and the strategist's own second version.</param>
/// <param name="Exact">Reads the game's own numbers instead of what a player sees.</param>
/// <param name="FillPurses">Gives an army its mercenaries' pay for one quarter at every visit to a town.</param>
/// <param name="Arm">An experiment: "caution", "roles", "both", "specialists" or "combined", or "zero" and "one" to check it.</param>
public sealed record Manner(bool Careful = false, int General = 3, bool Exact = false, string Arm = "baseline", bool FillPurses = false, int CalmMoney = 25_000, int CalmUnity = 720, int CalmTowns = 100, int WaverUnity = 1000, string Mix = "", int LightMen = 15_000, int LightEvery = 0, int TooManyArchers = 0, int DefendWeight = 0, int DefendTowns = 2, string Guards = "", string Changes = "", string Council = "");

/// <summary>The strategist in the player's place: one nation, its orders and its battles.</summary>
public sealed class Autopilot
{
    private const int Patience = 20;

    private readonly GameMemory m;
    private readonly Strategist player;
    private readonly Seat place;

    public Autopilot(GameMemory m, Game game, int nation, MapSelection selection, IStage stage, Manner manner)
    {
        this.m = m;
        Seat = new PlayerSeat(m, game, nation, selection, stage) { Exact = manner.Exact };
        General = manner.General == 0 ? null : new Focus(m, manner.General == 3, manner.Exact, () => game.Fixes);
        StrategistSettings settings = manner.Careful ? new() { Credit = 0.55, HoldUnity = 790 } : new();
        player = new Strategist(settings.With(manner.Changes), focusPlanning: General is not null)
        {
            UseFocusV3 = manner.General == 3, Preservation = manner.Careful ? ArmyPreservation.Conservative : ArmyPreservation.Standard,
            Trial = manner.Arm, Paying = manner.FillPurses, CalmMoney = manner.CalmMoney, CalmUnity = manner.CalmUnity, CalmTowns = manner.CalmTowns, WaverUnity = manner.WaverUnity, Mix = manner.Mix, LightMen = manner.LightMen, LightEvery = manner.LightEvery, TooManyArchers = manner.TooManyArchers, DefendWeight = manner.DefendWeight, DefendTowns = manner.DefendTowns, Guards = manner.Guards, Council = manner.Council, Mobilized = () => Seat.Mobilized,
        };
        place = new Seat(Seat, "", Seat.NationId, Seat.Order);
    }

    public PlayerSeat Seat { get; }

    /// <summary>Who leads the army in battles, or null for the original's computer general.</summary>
    public Focus? General { get; }

    /// <summary>Where the strategist writes its reasons.</summary>
    public TextWriter? Reasons { get => player.Trace; set => player.Trace = value; }

    /// <summary>All orders of a turn, without its end.</summary>
    public void PlayTurn() => player.Turn(place);

    /// <summary>Told when the original's computer general takes over a battle from <see cref="General"/>.</summary>
    public Action? Relieved { get; set; }

    /// <summary>
    /// Plays the player's turns in a battle until it is over. The original's map can have two units on one square, and then no click reaches the enemy's.
    /// If nothing has changed for many turns, the strategist does what a player can: it presses the button of the computer general.
    /// </summary>
    /// <param name="ordered">After every order, for a window to show it.</param>
    public void Lead(Game.Battle battle, Func<bool> over, Action ordered)
    {
        byte[] last = [];
        for (int turn = 0, still = 0; turn < 1000 && !over(); turn++)
        {
            byte[] units = m.At(BattleUnit.At(0), BattleUnit.At(BattleUnit.Count) - BattleUnit.At(0)).ToArray();
            still = units.SequenceEqual(last) ? still + 1 : 0;
            last = units;
            if (General is not null && still < Patience) General.PlayTurn(battle, over, ordered);
            else
            {
                Relieved?.Invoke();
                battle.LetComputerLead();
            }
        }
        if (!over()) throw new InvalidOperationException("A battle without an end.");
    }

    /// <summary>The answer to a nation that offers peace after a battle.</summary>
    public bool WantsPeace(int other) => player.AcceptBattlePeace(Seat.NameOf(other), Seat.Unity);

    /// <summary>The answer to the offer after the battle that has just ended.</summary>
    public bool Accepts(Game.PeaceOfferDialog offer) => WantsPeace(offer.Numbers[0] == Seat.Me ? offer.Numbers[1] : offer.Numbers[0]);

    /// <summary>To be called with the result of every battle.</summary>
    public void Fought() => Seat.Fought(m.I16(Addresses.ResultWinnerNation) == Seat.Me);
}
