using System.Reflection;
using IC2.Engine.Battle.Tactical;
using IC2.Engine.Battle.Tactical.General;
using IC2.Engine.Model;
using OpenIC2.Engine;

namespace OpenIC2.Trial;

/// <summary>
/// Lets a general of diegoami/imperial_conquest_2, Focus 2 or 3, lead the player's army on the battle map. It is shown the map as a player sees
/// it, and gives one order after another as clicks. Focus 3 first tries its plans on that project's own board, from what it can see. Enemy units'
/// quality and morale are guessed, as the original does not tell them; their shots can be counted, as every one is shown.
/// </summary>
public sealed class GuestGeneral(bool third, Ruleset rules)
{
    // That project keeps the parts of its general to itself.
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly MethodInfo Plans = typeof(FocusV3).GetMethod("Plans", Any)!, Score = typeof(FocusV3).GetMethod("Score", Any)!,
        Execute = typeof(ImprovedComputerGeneral).GetMethod("Execute", Any)!, Play = typeof(ImprovedComputerGeneral).GetMethod("PlayPlan", Any)!;

    private sealed class Middle : IBattleDraws
    {
        public int Random(int n) => n / 2;
    }

    private readonly TacticalContext context = TacticalContext.From(rules);
    private readonly ComputerGeneral opponent = new();
    private readonly double[] morale = new double[BattleUnit.Count];
    private readonly int[] men = new int[BattleUnit.Count];

    public int Orders { get; private set; }

    /// <summary>Clicks without effect. The original's map can lose a unit, or have two on one square, and then a click finds nobody or another.</summary>
    public int Lost { get; private set; }

    public void PlayTurn(Game.Battle battle, GameMemory m, Func<bool> over, bool exact)
    {
        TacticalBattleState state = Read(m, exact);
        int side = state.SideToMove, clock = state.Counter;
        object? plan = null;
        if (third && state.Placed) plan = ((System.Collections.IEnumerable)Plans.Invoke(null, [state, context])!).Cast<object?>().MaxBy(p => Judge(state, p, side));

        var stuck = new HashSet<int>();
        TacticalBattleRules board = context.Rules;
        Play.Invoke(null, [plan, !state.Placed, side == 0, clock, board.BoardWidth, board.BoardHeight, board.HomeRows,
            (Func<IReadOnlyList<ImprovedComputerGeneral.Piece>>)Pieces, (Action<ImprovedComputerGeneral.Order>)Send]);
        if (!over()) battle.EndTurn();

        IReadOnlyList<ImprovedComputerGeneral.Piece> Pieces() => over() ? [] : [.. Read(m, exact).Slots.Select((u, i) => (u, i)).Where(p => p.u.IsLive)
            .Select(p => new ImprovedComputerGeneral.Piece(p.i, state.SideOf(p.i) == 0 ? "attacker" : "defender", rules.UnitTypes[p.u.Type].Id, p.u.X, p.u.Y,
                p.u.Troops, p.u.Quality, p.u.Morale, stuck.Contains(p.i) ? 0 : p.u.Moves, p.u.Shots))];

        void Send(ImprovedComputerGeneral.Order order)
        {
            if (over()) return;
            Orders++;
            byte[] before = Units();
            Click(order.Unit, false);
            if (order.Action is "place" or "move") battle.Click(order.X, order.Y, false);
            else Click(order.X, order.Action == "shoot");
            if (over() || !Units().SequenceEqual(before)) return;
            Lost++;
            stuck.Add(order.Unit);      // it would try the same for ever
        }

        byte[] Units() => m.At(BattleUnit.At(0), BattleUnit.At(BattleUnit.Count) - BattleUnit.At(0)).ToArray();
        void Click(int unit, bool rightButton) => battle.Click(m.I16(BattleUnit.At(unit) + BattleUnit.X), m.I16(BattleUnit.At(unit) + BattleUnit.Y), rightButton);
    }

    /// <summary>What a plan leads to by the end of the enemy's next turn, if all chances come out in the middle. As in FocusV3.Move.</summary>
    private double Judge(TacticalBattleState state, object? plan, int side)
    {
        var chances = new Middle();
        TacticalBattleState after = TacticalHalfRound.End((TacticalBattleState)Execute.Invoke(null, [state, context, chances, plan])!, context, chances);
        if (!after.IsOver) after = TacticalHalfRound.End(opponent.Move(after, context, chances), context, chances);
        return (double)Score.Invoke(null, [after, side])!;
    }

    private TacticalBattleState Read(GameMemory m, bool exact)
    {
        int side = m.I16(Addresses.BattleSide);
        bool placed = m.U8(Addresses.BattleFlag) != 0;
        if (!placed) Array.Clear(men);
        Watch(m);
        bool Computer(int s) => m.U8(Nation.At(m.I16(Army.At(m.I16(Addresses.BattleWords + s * 2)) + Army.Owner)) + Nation.Human) == 0;
        return new("a", "d", side, placed, m.I16(Addresses.BattleTurn), false, ValueList.From(Enumerable.Range(0, BattleUnit.Count).Select(i =>
            {
                int u = BattleUnit.At(i), quality = m.I16(u + BattleUnit.Quality), spirit = m.I16(u + BattleUnit.Morale);
                if (!exact && i / 20 != side) (quality, spirit) = (OriginalSeat.Sight.Quality, (int)morale[i]);
                else if (!exact) spirit = Math.Max(27, spirit) is var known ? (known - 27) / 8 * 8 + 31 : 0;        // the original shows one of its words
                return new TacticalSlot(m.I16(u + BattleUnit.X), m.I16(u + BattleUnit.Y), m.I16(u + BattleUnit.Label), m.I16(u + BattleUnit.Type), m.I16(u + BattleUnit.Troops),
                    quality, spirit, m.I16(u + BattleUnit.Moves), m.I16(u + BattleUnit.Shots), i / 20 == side ? m.I16(u + BattleUnit.Target) : -1, "");
            })),
            ValueList.From(Enumerable.Range(0, Game.Battle.Width * Game.Battle.Height).Select(i => (int)m.I16(Addresses.BattleGrid + i * 2))),
            ValueList.From(new[] { Computer(0), Computer(1) }), ValueList.From(new[] { false, false }),
            ValueList.From(new int[BattleUnit.Count]), -1, ValueList<TacticalEvent>.Empty);
    }

    /// <summary>A guess at every unit's morale from what can be seen: it falls with the men lost, and with every unit of its army that runs.</summary>
    private void Watch(GameMemory m)
    {
        var fled = new int[2];
        for (int i = 0; i < men.Length; i++)
        {
            int now = m.I16(BattleUnit.At(i) + BattleUnit.Troops);
            if (men[i] == 0 && now > 0) (men[i], morale[i]) = (now, OriginalSeat.Sight.Morale + 2 * OriginalSeat.Sight.Quality);
            else if (men[i] > 0 && now <= 0) (men[i], fled[i / 20]) = (-1, fled[i / 20] + 1);
            else if (men[i] > now && now > 0) (men[i], morale[i]) = (now, morale[i] - 20.0 * (men[i] - now) / men[i]);
        }
        for (int i = 0; i < men.Length; i++) morale[i] = Math.Max(28, morale[i] - 6 * fled[i / 20]);
    }
}
