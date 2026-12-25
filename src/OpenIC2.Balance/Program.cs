// Measures what the fixes do to the balance of the game, with the player's own copy of the original's data file.
//
//   OpenIC2.Balance DATA games|world|battles [--games N] [--years N] [--first N]
//
// games:   half of the nations play with a fix, half without; then the same again with the halves exchanged. How many cities does each half end with?
// world:   all nations with a fix against none, with the same random numbers at the start. How does the world look in the end?
// battles: two armies led by the computer on the battle map, one of them with a fix; then the other. Who wins?
using OpenIC2.Engine;

byte[] data = File.ReadAllBytes(args[0]);
int Option(string name, int otherwise) => Array.IndexOf(args, name) is >= 0 and var i ? int.Parse(args[i + 1]) : otherwise;
int first = Option("--first", 0), games = Option("--games", 40), years = Option("--years", 5);
switch (args[1])
{
    case "games":
        foreach (Fixes fix in (Fixes[])[Fixes.None, Fixes.Spending, Fixes.Hunger, Fixes.Leftovers, Fixes.Spending | Fixes.Hunger | Fixes.Leftovers])
            Report($"{fix}", Each(seed => Halves(seed, fix)), "cities more per nation with it");
        break;
    case "world":
        foreach (Fixes fix in (Fixes[])[Fixes.None, Fixes.Resentment, Fixes.Spending, Fixes.Hunger, Fixes.Leftovers, Fixes.All])
        {
            double[][] worlds = Each(seed => World(seed, fix));
            string[] names = ["nations alive", "cities of the largest", "wars at the end", "sour relations at the end", "nations in debt", "armies", "troops in thousands"];
            Console.WriteLine($"{fix}: " + string.Join(", ", names.Select((name, i) => $"{name} {Mean(worlds.Select(w => w[i])):0.0} ± {Error(worlds.Select(w => w[i])):0.0}")));
        }
        break;
    case "battles":
        foreach (Fixes fix in (Fixes[])[Fixes.None, Fixes.Shots, Fixes.Placement, Fixes.Shots | Fixes.Placement])
        {
            (int won, int fought, int changed) = Battles(fix);
            // Without the fix each side's result is the same battle, so together they win exactly half. Only results that change say something.
            int more = won - fought / 2;
            Console.WriteLine($"{fix}: {more:+0;-0;0} ± {Math.Sqrt(changed):0} wins in {fought} battles because of it, {(double)more / fought:+0.0%;-0.0%;0.0%}; {changed} ended otherwise than without");
        }
        break;
    default: throw new ArgumentException("games, world or battles");
}

T[] Each<T>(Func<uint, T> play)
{
    var results = new T[games];
    Parallel.For(0, games, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, i => results[i] = play((uint)(first + i) * 7919 + 1));
    return results;
}

static double Mean(IEnumerable<double> values) => values.Average();

// The standard error of a mean.
static double Error(IEnumerable<double> values)
{
    double[] v = [.. values];
    double mean = v.Average();
    return Math.Sqrt(v.Sum(x => (x - mean) * (x - mean)) / (v.Length - 1) / v.Length);
}

static void Report(string name, double[] differences, string what) =>
    Console.WriteLine($"{name}: {Mean(differences):+0.00;-0.00;0.00} ± {Error(differences):0.00} {what}, {differences.Length} pairs of games");

double Halves(uint seed, Fixes fix)
{
    int[] order = [.. Enumerable.Range(0, 16)];
    new Random((int)seed).Shuffle(order);
    var half = order.Take(8).ToHashSet();
    double Play(bool exchanged)
    {
        var table = new Table(data, seed, nation => half.Contains(nation) != exchanged ? fix : Fixes.None);
        table.Watch(years);
        double with = Enumerable.Range(0, 16).Where(n => half.Contains(n) != exchanged).Average(n => (double)table.Cities(n));
        double without = Enumerable.Range(0, 16).Where(n => half.Contains(n) == exchanged).Average(n => (double)table.Cities(n));
        return with - without;
    }
    return (Play(false) + Play(true)) / 2;
}

double[] World(uint seed, Fixes fix)
{
    var table = new Table(data, seed, _ => fix);
    table.Watch(years);
    GameMemory m = table.Memory;
    int[] nations = [.. Enumerable.Range(0, 16)];
    short Relation(int a, int b) => m.I16(Nation.At(a) + Nation.Relations + b * 2);
    var pairs = (from a in nations from b in nations where a < b && table.Cities(a) > 0 && table.Cities(b) > 0 select Relation(a, b)).ToArray();
    int[] armies = [.. Enumerable.Range(0, m.I16(Addresses.ArmyCount)).Where(a => m.I16(Army.At(a) + Army.Owner) >= 0)];
    return [nations.Count(n => table.Cities(n) > 0), nations.Max(table.Cities), pairs.Count(r => r == 3), pairs.Count(r => r < 0),
        nations.Count(n => table.Cities(n) > 0 && m.I32(Nation.At(n) + Nation.Treasury) < 0), armies.Length,
        armies.Sum(a => Enumerable.Range(0, Army.UnitCount).Sum(u => m.I16(Army.UnitAt(a, u) + Unit.Troops))) / 1000.0];
}

(int Won, int Fought, int Changed) Battles(Fixes fix)
{
    (int, int, int)[] results = Each(seed =>
    {
        // Armies as they are after a while, in two nations that both count as players, so that both are led in the same way.
        var table = new Table(data, seed, _ => Fixes.None);
        table.Watch(1);
        byte[] state = table.Memory.Image.ToArray();
        var random = new Random((int)seed);
        int won = 0, fought = 0, changed = 0;
        for (int i = 0; i < 6; i++)
        {
            int[] armies = [.. Enumerable.Range(0, table.Memory.I16(Addresses.ArmyCount)).Where(a => table.Memory.I16(Army.At(a) + Army.Owner) >= 0
                && table.Memory.I16(Army.At(a) + Army.Cell) >= 0 && table.Memory.I16(Army.UnitAt(a, 3) + Unit.Troops) > 0)];
            int one = armies[random.Next(armies.Length)], other = armies[random.Next(armies.Length)];
            if (table.Memory.I16(Army.At(one) + Army.Owner) == table.Memory.I16(Army.At(other) + Army.Owner)) continue;
            uint luck = (uint)random.Next();
            int? plain = table.Fight(state, one, other, luck, -1, fix), attacker = table.Fight(state, one, other, luck, 0, fix), defender = table.Fight(state, one, other, luck, 1, fix);
            if (plain is null || attacker is null || defender is null) continue;
            fought += 2;
            won += (attacker == 0 ? 1 : 0) + (defender == 1 ? 1 : 0);
            changed += (attacker != plain ? 1 : 0) + (defender != plain ? 1 : 0);
        }
        return (won, fought, changed);
    });
    return (results.Sum(r => r.Item1), results.Sum(r => r.Item2), results.Sum(r => r.Item3));
}

/// <summary>A game that only the computer plays, where each nation can have its own fixes.</summary>
sealed class Table : IGameEvents
{
    private readonly Func<int, Fixes> fixes;
    private readonly Game game;
    private int fixedSide = -1;
    private Fixes sideFix;
    private Game.Battle? battle;

    public GameMemory Memory { get; } = new();

    public Table(byte[] data, uint seed, Func<int, Fixes> fixes)
    {
        this.fixes = fixes;
        game = new Game(Memory, this);
        GameFiles.LoadData(Memory, new MemoryStream(data));
        Memory.SetU32(Addresses.RandomSeed, seed);
        game.InitialiseNewGame(600, 0);
    }

    /// <summary>A conquered nation has no unity, but the original leaves its last number of cities where it was.</summary>
    public int Cities(int nation) => Memory.I16(Nation.At(nation) + Nation.Unity) > 0 ? Memory.I16(Nation.At(nation) + Nation.Cities) : 0;

    public void Watch(int years)
    {
        for (int round = 0; round < years * 24; round++)
        {
            byte[] before = Memory.Image.ToArray();
            for (uint attempt = 1; ; attempt++)
            {
                try
                {
                    game.PlayRound();
                    break;
                }
                catch (DivideByZeroException) when (attempt < 20)      // a fault of the original; go on with other random numbers, like the program
                {
                    before.CopyTo(Memory.Image);
                    Memory.SetU32(Addresses.RandomSeed, Memory.U32(Addresses.RandomSeed) + attempt * 104729);
                }
            }
        }
    }

    /// <summary>Lets two armies fight on the battle map. Returns the winning side, or null if there was none.</summary>
    public int? Fight(byte[] state, int attacker, int defender, uint seed, int side, Fixes fix)
    {
        state.CopyTo(Memory.Image);
        Memory.SetU32(Addresses.RandomSeed, seed);
        foreach (int a in (int[])[attacker, defender]) Memory.SetU8(Nation.At(Memory.I16(Army.At(a) + Army.Owner)) + Nation.Human, 1);
        (fixedSide, sideFix, battle) = (side, fix, null);
        try
        {
            game.AttackArmy(attacker, defender);
            for (int i = 0; i < 6 && battle is not null && Memory.U8(Addresses.InBattle) != 0; i++) battle.LetComputerLead();
        }
        catch (Exception e) when (e is DivideByZeroException or InvalidDataException)
        {
            return null;
        }
        if (battle is null || Memory.U8(Addresses.InBattle) != 0) return null;
        return Enumerable.Range(0, 20).Any(u => Memory.I16(BattleUnit.At(u) + BattleUnit.Troops) > 0) ? 0 : 1;
    }

    public void TurnStarts() => game.Fixes = fixes(Memory.I16(Addresses.CurrentNation));

    // In a battle the fixes in question are asked for right after a sound.
    public void PlaySound(int number)
    {
        if (battle is not null) game.Fixes = Memory.I16(Addresses.BattleSide) == fixedSide ? sideFix : Fixes.None;
    }

    public void StartBattle()
    {
        battle = game.BattleMap();
        battle.Start();
    }

    public void NationEnabled(int nation) { }
    public void NationDisabled(int nation) { }
    public void RefreshWindows() { }
    public void HumanLeaderFalls(int nation) { }
    public void Pause(int tenths) { }
    public void BattleTurnEnds() { }
    public bool TakeOver() => false;
    public void BattleEnds() { }
    public void Refuse(string message) { }
    public bool Confirm(string question) => true;
}
