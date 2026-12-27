using OpenIC2.Engine;
using OpenIC2.Strategy;

namespace OpenIC2.Trial;

/// <summary>
/// What one more full unit of each type is worth on the battle map. The strategist's general leads a player's army, without anything the original gives
/// only to computer nations, against the original's computer general. After artifacts/experiments/adaptive/Arena.cs of Open Imperial Conquest.
/// </summary>
public static class Arena
{
    private static readonly string[] Names = ["light_infantry", "heavy_infantry", "archers", "light_cavalry", "heavy_cavalry"];
    private static readonly int[] Sizes = [15000, 6000, 3500, 7000, 2500], Mixed = [1, 2, 0, 4, 3], Armoured = [1, 1, 4, 2, 1];

    /// <param name="times">How often the armies are repeated: 1 for the other project's test, 2 for larger armies.</param>
    public static void Run(byte[] data, string file, int times)
    {
        using var output = new StreamWriter(new FileStream(file, FileMode.CreateNew));
        output.WriteLine("seed\tattacking\tcore\tenemy\tcount\tadded\twon\tsurvivors");
        var rows = from attack in new[] { true, false } from core in new[] { Mixed, Armoured } from enemy in new[] { Mixed, Armoured } from count in new[] { 6, 8, 10 }
                   from seed in Enumerable.Range(71001, 24) from added in Enumerable.Range(-1, 6) select (attack, core, enemy, count, seed, added);
        foreach (string line in rows.AsParallel().AsOrdered().WithDegreeOfParallelism(5).Select(r =>
        {
            int[] own = [.. Enumerable.Repeat(r.core, times).SelectMany(u => u), .. r.added < 0 ? Array.Empty<int>() : Enumerable.Repeat(r.added, times)];
            int[] foes = [.. Enumerable.Range(0, r.count * times).Select(i => r.enemy[i % 5])];
            (bool won, int left) = Fight(data, (uint)r.seed, r.attack, own, foes);
            return string.Join('\t', r.seed, r.attack ? 1 : 0, r.core == Mixed ? "mixed" : "armoured", r.enemy == Mixed ? "mixed" : "armoured", r.count * times, r.added < 0 ? "none" : Names[r.added], won ? 1 : 0, left);
        })) output.WriteLine(line);
    }

    /// <summary>One battle with units of full strength, quality 5 and morale 70.</summary>
    private static (bool Won, int Survivors) Fight(byte[] data, uint seed, bool attack, int[] own, int[] foes)
    {
        var m = new GameMemory();
        var events = new Watcher();
        var game = new Game(m, events);
        GameFiles.LoadData(m, new MemoryStream(data));
        m.SetU32(Addresses.RandomSeed, seed);
        m.SetU8(Nation.At(0) + Nation.Human, 1);
        m.SetI16(Addresses.ArmyCount, 2);
        int me = attack ? 0 : 1;
        for (int side = 0; side < 2; side++)
        {
            int army = Army.At(side);
            int[] units = side == me ? own : foes;
            m.SetI16(army + Army.Owner, side == me ? 0 : 1);
            m.SetI16(army + Army.Morale, 70);
            m.SetI16(army + Army.Moves, 5);
            for (int u = 0; u < Army.UnitCount; u++)
            {
                int unit = Army.UnitAt(side, u);
                m.SetI16(unit + Unit.Troops, u < units.Length ? Sizes[units[u]] : 0);
                m.SetI16(unit + Unit.Type, u < units.Length ? units[u] : 0);
                m.SetI16(unit + Unit.Quality, 5);
            }
            m.SetI16(Addresses.BattleWords + side * 2, side);
        }
        m.SetI16(Addresses.CurrentNation, attack ? 0 : 1);
        Game.Battle battle = game.BattleMap();
        battle.Start();
        var general = new Focus(m, third: true);
        for (int turn = 0; turn < 1000 && !events.Over; turn++) general.PlayTurn(battle, () => events.Over, () => { });
        if (!events.Over) throw new InvalidOperationException("A battle without an end.");
        int Left(int side) => Enumerable.Range(side * Army.UnitCount, Army.UnitCount).Sum(u => Math.Max(0, (int)m.I16(BattleUnit.At(u) + BattleUnit.Troops)));
        return (Left(me) > 0 && Left(1 - me) == 0, Left(me));
    }

    private sealed class Watcher : IGameEvents
    {
        public bool Over { get; private set; }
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
    }
}
