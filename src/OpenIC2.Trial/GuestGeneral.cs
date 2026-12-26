using IC2.Engine.Battle.Tactical;
using IC2.Engine.Model;
using OpenIC2.Engine;

namespace OpenIC2.Trial;

/// <summary>
/// Lets a general of diegoami/imperial_conquest_2 lead the player's army on the battle map. It is shown the map as it stands and plays its
/// turn on that project's own board. The orders it gave there are then given here, as clicks on the map. Both follow the same rules with the
/// same random numbers, so the two boards have to look the same afterwards, and <see cref="Differences"/> counts the turns when they do not.
/// </summary>
public sealed class GuestGeneral(ITacticalGeneral general, Ruleset rules)
{
    private readonly TacticalContext context = TacticalContext.From(rules);

    public int Turns { get; private set; }

    public int Differences { get; private set; }

    public void PlayTurn(Game.Battle battle, GameMemory m, Func<bool> over)
    {
        TacticalBattleState before = Read(m);
        var draws = new DelphiBattleDraws(m.U32(Addresses.RandomSeed));
        TacticalBattleState after = before.Placed ? general.Move(before, context, draws) : general.Place(before, context, draws);
        Turns++;
        foreach (TacticalEvent happened in after.Log)
        {
            if (over()) break;
            switch (happened)
            {
                case TacticalPlacedEvent e: Order(e.Slot, e.ToX, e.ToY); break;
                case TacticalMovedEvent e: Order(e.Slot, e.ToX, e.ToY); break;
                case TacticalTargetSetEvent e: OrderAgainst(e.Slot, e.Target, false); break;
                case TacticalShotEvent e: OrderAgainst(e.Shooter, e.Target, true); break;
            }
        }
        if (over()) return;         // its last shot ended the battle
        TacticalBattleState here = Read(m);
        if (draws.RandSeed != m.U32(Addresses.RandomSeed) || !here.Slots.Select(Shown).SequenceEqual(after.Slots.Select(Shown))) Differences++;
        battle.EndTurn();

        (int X, int Y) Place(int unit) => (m.I16(BattleUnit.At(unit) + BattleUnit.X), m.I16(BattleUnit.At(unit) + BattleUnit.Y));
        void Order(int unit, int x, int y)
        {
            battle.Click(Place(unit).X, Place(unit).Y, false);
            battle.Click(x, y, false);
        }
        void OrderAgainst(int unit, int enemy, bool shoot)
        {
            battle.Click(Place(unit).X, Place(unit).Y, false);
            battle.Click(Place(enemy).X, Place(enemy).Y, shoot);
        }
    }

    private static object? Shown(TacticalSlot u) => u.IsLive ? (u.X, u.Y, u.Type, u.Troops, u.Quality, u.Morale, u.Moves, u.Shots, u.Target) : null;

    private static TacticalBattleState Read(GameMemory m)
    {
        bool Computer(int side) => m.U8(Nation.At(m.I16(Army.At(m.I16(Addresses.BattleWords + side * 2)) + Army.Owner)) + Nation.Human) == 0;
        return new("a", "d", m.I16(Addresses.BattleSide), m.U8(Addresses.BattleFlag) != 0, m.I16(Addresses.BattleTurn), false,
            ValueList.From(Enumerable.Range(0, BattleUnit.Count).Select(BattleUnit.At).Select(u => new TacticalSlot(m.I16(u + BattleUnit.X), m.I16(u + BattleUnit.Y),
                m.I16(u + BattleUnit.Label), m.I16(u + BattleUnit.Type), m.I16(u + BattleUnit.Troops), m.I16(u + BattleUnit.Quality), m.I16(u + BattleUnit.Morale),
                m.I16(u + BattleUnit.Moves), m.I16(u + BattleUnit.Shots), m.I16(u + BattleUnit.Target), ""))),
            ValueList.From(Enumerable.Range(0, Game.Battle.Width * Game.Battle.Height).Select(i => (int)m.I16(Addresses.BattleGrid + i * 2))),
            ValueList.From(new[] { Computer(0), Computer(1) }), ValueList.From(new[] { false, false }),
            ValueList.From(Enumerable.Range(0, BattleUnit.Count).Select(i => (int)m.I16(Addresses.BattleTargets + i * 2))), -1, ValueList<TacticalEvent>.Empty);
    }
}
