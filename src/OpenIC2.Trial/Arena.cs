using System.Text.Json;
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
        foreach (string line in rows.AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(r =>
        {
            int[] own = [.. Enumerable.Repeat(r.core, times).SelectMany(u => u), .. r.added < 0 ? Array.Empty<int>() : Enumerable.Repeat(r.added, times)];
            int[] foes = [.. Enumerable.Range(0, r.count * times).Select(i => r.enemy[i % 5])];
            (bool won, int left) = Fight(data, (uint)r.seed, r.attack, [.. own.Select(Full)], [.. foes.Select(Full)]);
            return string.Join('\t', r.seed, r.attack ? 1 : 0, r.core == Mixed ? "mixed" : "armoured", r.enemy == Mixed ? "mixed" : "armoured", r.count * times, r.added < 0 ? "none" : Names[r.added], won ? 1 : 0, left);
        })) output.WriteLine(line);
    }

    private static UnitView Full(int type) => new(Names[type], Sizes[type], 5, false);

    /// <summary>
    /// The same soldiers before and after an exchange, against the same enemies. At most two exchanges a game are taken, of armies that were not in the
    /// other one, with six units or more each.
    /// </summary>
    /// <param name="traces">Files with the strategist's reasons.</param>
    public static void Exchanges(byte[] data, IEnumerable<string> traces, string file)
    {
        List<Dictionary<string, UnitView[]>> pairs = [];
        string[] kinds = ["field", "train", "afterField", "afterTrain"];
        foreach (string trace in traces)
        {
            var used = new HashSet<string>();
            foreach (string line in File.ReadLines(trace).Where(l => l.StartsWith("EXCHANGE ", StringComparison.Ordinal)))
            {
                using JsonDocument record = JsonDocument.Parse(line[9..]);
                JsonElement root = record.RootElement;
                string[] ids = [root.GetProperty("fieldId").GetString()!, root.GetProperty("trainId").GetString()!];
                var units = kinds.ToDictionary(k => k, k => root.GetProperty(k).Deserialize<UnitView[]>()!);
                if (ids.Any(used.Contains) || units["field"].Length < 6 || units["train"].Length < 6) continue;
                pairs.Add(units);
                used.UnionWith(ids);
                if (used.Count == 4) break;
            }
        }
        using var output = new StreamWriter(new FileStream(file, FileMode.CreateNew));
        output.WriteLine("pair\tseed\tattacking\tenemy\tformation\twon\tmen\tsurvivors\tsiege");
        var rows = from pair in Enumerable.Range(0, pairs.Count) from attack in new[] { true, false } from enemy in new[] { Mixed, Armoured } from seed in Enumerable.Range(74001, 8)
                   from kind in kinds select (pair, attack, enemy, seed, kind);
        foreach (string line in rows.AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(r =>
        {
            UnitView[] own = pairs[r.pair][r.kind], foes = [.. Enumerable.Range(0, Math.Clamp(pairs[r.pair]["field"].Length, 6, 14)).Select(i => Full(r.enemy[i % 5]))];
            (bool won, int left) = Fight(data, (uint)r.seed, r.attack, own, foes);
            return string.Join('\t', r.pair, r.seed, r.attack ? 1 : 0, r.enemy == Mixed ? "mixed" : "armoured", r.kind, won ? 1 : 0, own.Sum(u => u.Troops), left,
                own.Sum(u => u.Troops * (u.UnitTypeId == "archers" ? 3 : 1)));
        })) output.WriteLine(line);
    }

    /// <summary>One battle, both armies with morale 70.</summary>
    private static (bool Won, int Survivors) Fight(byte[] data, uint seed, bool attack, UnitView[] own, UnitView[] foes)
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
            UnitView[] units = side == me ? own : foes;
            m.SetI16(army + Army.Owner, side == me ? 0 : 1);
            m.SetI16(army + Army.Morale, 70);
            m.SetI16(army + Army.Moves, 5);
            for (int u = 0; u < Army.UnitCount; u++)
            {
                int unit = Army.UnitAt(side, u);
                m.SetI16(unit + Unit.Troops, u < units.Length ? units[u].Troops : 0);
                m.SetI16(unit + Unit.Type, u < units.Length ? Array.IndexOf(Names, units[u].UnitTypeId) : 0);
                m.SetI16(unit + Unit.Quality, u < units.Length ? units[u].Quality : 0);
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
