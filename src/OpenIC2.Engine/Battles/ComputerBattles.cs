using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

public sealed partial class Game
{
    /// <summary>
    /// Computer nations fight each other on the battle map too, unseen. The original keeps the map for human players and settles the others' battles by
    /// comparing strengths, original 0x44AEE4; so it is with this off. Only the fight changes, not what follows from it. It can change at any time, and is
    /// not part of a saved game.
    /// </summary>
    public bool ComputerBattlesOnMap { get; set; }

    /// <summary>
    /// The battle map's rules, played on a copy, so that nothing of it shows. The winning army keeps what is left of it. Null if the battle has no end,
    /// which the rules do not exclude; then nothing has changed.
    /// </summary>
    /// <returns>Whether the attacker has won.</returns>
    private bool? FightOnMap(int a, int d)
    {
        var copy = new GameMemory();
        m.Image.CopyTo(copy.Image);
        copy.SetI16(BattleWords, a);
        copy.SetI16(BattleWords + 2, d);
        copy.SetU8(InBattle, 0);
        copy.SetU8(BattleFlag, 0);
        try
        {
            new Game(copy, new Unseen()) { Fixes = Fixes }.BattleMap().Start();
        }
        catch (EndlessBattleException)
        {
            return null;
        }

        bool attackerWins = Enumerable.Range(0, Army.UnitCount).Any(u => copy.I16(BattleUnit.At(u) + BattleUnit.Troops) > 0);
        int winner = attackerWins ? a : d, first = attackerWins ? 0 : Army.UnitCount, count = 0;
        // Going to the map has put the strongest units first and raised the morale.
        copy.At(Army.At(winner), ArmyBytes).CopyTo(m.At(Army.At(winner), ArmyBytes));
        for (int u = 0; u < Army.UnitCount; u++)
        {
            short left = copy.I16(BattleUnit.At(first + u) + BattleUnit.Troops);
            if (left <= 0) continue;
            copy.At(Army.UnitAt(winner, u), Army.UnitBytes).CopyTo(m.At(Army.UnitAt(winner, count), Army.UnitBytes));
            m.SetI16(Army.UnitAt(winner, count++) + Unit.Troops, left);
        }
        for (; count < Army.UnitCount; count++) m.SetI16(Army.UnitAt(winner, count) + Unit.Troops, 0);
        DrawArmy(winner);
        m.SetU32(RandomSeed, copy.U32(RandomSeed));
        return attackerWins;
    }

    private sealed class EndlessBattleException : Exception;

    private sealed class Unseen : IGameEvents
    {
        private int turns;

        public void BattleTurnEnds()
        {
            if (++turns > 1000) throw new EndlessBattleException();
        }

        public void PlaySound(int number) { }
        public void NationEnabled(int nation) { }
        public void NationDisabled(int nation) { }
        public void RefreshWindows() { }
        public void HumanLeaderFalls(int nation) { }
        public void TurnStarts() { }
        public void StartBattle() { }
        public void Pause(int tenths) { }
        public bool TakeOver() => false;
        public void BattleEnds() { }
        public void Refuse(string message) { }
        public bool Confirm(string question) => true;
    }
}
