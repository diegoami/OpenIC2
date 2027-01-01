// A trial: can the strategist win under the original's rules? See docs/strategist-trial.md.
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using OpenIC2.Engine;
using OpenIC2.Strategy;
using OpenIC2.Trial;
using YamlDotNet.Core;

try
{
    return Run(args);
}
catch (Exception error) when (error is ArgumentException or FormatException or OverflowException or IOException
    or JsonException or YamlException or SqliteException)
{
    Console.Error.WriteLine(error is YamlException { InnerException: { } inner }
        ? $"{error.Message} {inner.Message}" : error.Message);
    return 1;
}

static int Run(string[] args)
{
    if (args.Length == 0 || args[0] == "--help")
    {
        Console.WriteLine("""
            OpenIC2.Trial DATA [--config FILE] [--nations NAMES] [--seeds FIRST[-LAST]] [--catalog DB]
              [--battles map|formula] [--general focus3|focus2|computer] [--sight player|exact]
              [--planning standard|conservative] [--others formula|map] [--fixes none|all] [--turns N]
              [--arm NAME] [--no-council] [--trace FILE] [--refused] [--verify] [--verify-all]
            OpenIC2.Trial --list-winners DB [--nations NAMES] [--seeds FIRST[-LAST]] [--profiles]
            OpenIC2.Trial DATA --catalog DB --winner ID
            OpenIC2.Trial DATA --arena FILE [--times N]
            OpenIC2.Trial DATA --exchanges FILE [--traces FOLDER]
            """);
        return 0;
    }

    string? Option(string name)
    {
        int index = Array.IndexOf(args, name, args[0] == "--list-winners" ? 0 : 1);
        if (index < 0) return null;
        if (index + 1 == args.Length || args[index + 1].StartsWith("--", StringComparison.Ordinal))
            throw new ArgumentException($"{name} requires a value.");
        return args[index + 1];
    }

    string[] names = ["rome", "carthage", "seleucid", "ptolemaic", "macedonia", "numidia", "gaul", "greece", "celtiberia", "illyria", "dacia", "bithynia", "galatia", "armenia", "media", "thracia"];
    string[] Nations(string? list, string[] defaults)
    {
        string[] chosen = list?.Split(',', StringSplitOptions.TrimEntries) ?? defaults;
        foreach (string nation in chosen)
            if (!names.Contains(nation, StringComparer.Ordinal)) throw new ArgumentException($"Unknown nation '{nation}'.");
        return chosen;
    }

    if (args[0] == "--list-winners")
    {
        using var list = new WinnerCatalog(Option("--list-winners")!);
        string[] chosen = Nations(Option("--nations"), names);
        var (first, last) = SeedRange(Option("--seeds"), 0, uint.MaxValue);
        Console.WriteLine("id\tnation\tseed\tturn\ttowns\tplanning\tfixes\trevision\torder-fingerprint");
        foreach (Winner row in list.List(chosen.Length == 1 ? chosen[0] : null, first, last))
        {
            if (!chosen.Contains(row.Nation, StringComparer.Ordinal)) continue;
            Console.WriteLine($"{row.Id}\t{row.Nation}\t{row.Seed}\t{row.Turn}\t{row.Towns}\t"
                + $"{(row.Profile.Manner.Careful ? "conservative" : "standard")}\t{row.Profile.Fixes}\t{row.Revision}\t{row.Fingerprint}");
            if (args.Contains("--profiles")) Console.WriteLine(JsonSerializer.Serialize(row.Profile));
        }
        return 0;
    }

    if (Option("--arena") is { } results)
    {
        Arena.Run(File.ReadAllBytes(args[0]), results, int.Parse(Option("--times") ?? "1", CultureInfo.InvariantCulture));
        return 0;
    }
    if (Option("--exchanges") is { } fought)
    {
        Arena.Exchanges(File.ReadAllBytes(args[0]), Directory.EnumerateFiles(Option("--traces") ?? ".", "*.trace", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal), fought);
        return 0;
    }

    string? catalogPath = Option("--catalog");
    Winner? expected = null;
    TrialProfile profile;
    string[] nations;
    long firstSeed, lastSeed;
    if (Option("--winner") is { } winner)
    {
        if (catalogPath is null) throw new ArgumentException("--winner requires --catalog.");
        string[] overrides = ["--config", "--nations", "--seeds", "--planning", "--general", "--sight", "--arm",
            "--no-council", "--battles", "--others", "--fixes", "--turns"];
        if (overrides.Any(args.Contains)) throw new ArgumentException("--winner uses the saved profile, nation and seed.");
        using var source = new WinnerCatalog(catalogPath);
        expected = source.Get(long.Parse(winner, CultureInfo.InvariantCulture));
        profile = expected.Profile;
        nations = Nations(expected.Nation, []);
        (firstSeed, lastSeed) = (expected.Seed, expected.Seed);
        if (expected.Revision != WinnerCatalog.Revision)
            Console.Error.WriteLine($"Winner {expected.Id} was recorded on {expected.Revision}; this build is {WinnerCatalog.Revision}.");
    }
    else
    {
        TrialOptions options = Option("--config") is { } path ? TrialOptions.Load(path) : new();
        profile = (options with
        {
            Planning = Option("--planning") ?? options.Planning,
            General = Option("--general") ?? options.General,
            Sight = Option("--sight") ?? options.Sight,
            Arm = Option("--arm") ?? options.Arm,
            Council = options.Council && !args.Contains("--no-council"),
            Battles = Option("--battles") ?? options.Battles,
            Others = Option("--others") ?? options.Others,
            Fixes = Option("--fixes") ?? options.Fixes,
            Turns = Option("--turns") is { } turns ? int.Parse(turns, CultureInfo.InvariantCulture) : options.Turns,
        }).Resolve();
        nations = Nations(Option("--nations"), ["ptolemaic"]);
        (firstSeed, lastSeed) = SeedRange(Option("--seeds"), 1, 1);
    }

    bool verifyAll = args.Contains("--verify-all");
    bool verify = verifyAll || catalogPath is not null || args.Contains("--verify");
    if (verify && profile.Manner.General == 0)
        throw new ArgumentException("Order replay verification requires focus2 or focus3.");
    string? tracePath = Option("--trace");
    byte[] data = File.ReadAllBytes(args[0]);
    using var catalog = catalogPath is not null && expected is null ? new WinnerCatalog(catalogPath, write: true) : null;

    int status = 0;
    foreach (string nation in nations)
        for (long seed = firstSeed; seed <= lastSeed; seed++)
        {
            var clock = Stopwatch.StartNew();
            Table NewTable() => new(data, (uint)seed, Array.IndexOf(names, nation), profile.BattlesOnMap,
                profile.OthersOnMap, profile.Manner, profile.Fixes);

            var table = NewTable();
            var record = verify ? new Replay() : null;
            record?.Record(table);
            using TextWriter? trace = tracePath is null ? null : new StreamWriter(tracePath);
            table.Pilot.Reasons = trace;
            table.Fight();
            PlayerSeat seat = table.Pilot.Seat;
            var held = new List<int>();
            int peak = 0;
            bool stuck = false;
            while (!seat.Over && seat.Turn < profile.Turns && !stuck)
            {
                table.Pilot.PlayTurn();
                if (seat.Over) break;
                peak = Math.Max(peak, seat.Holds(seat.Me));
                if (seat.Turn % 60 == 0) held.Add(seat.Holds(seat.Me));
                try
                {
                    seat.EndTurn();
                }
                catch (DivideByZeroException)
                {
                    stuck = true;           // the original's crash, whatever chance decides
                    break;
                }
                record?.TurnOver(seat.Memory);
            }

            int cities = seat.Holds(seat.Me);
            int turn = table.EndTurnNumber ?? seat.Turn;
            bool won = table.End.Contains("Mediterranean", StringComparison.Ordinal);
            string result = won ? "WON" : table.End.Contains("20 years", StringComparison.Ordinal) ? "time" : seat.Over ? "lost" : stuck ? "stuck" : "stopped";
            Console.WriteLine($"{nation} {seed} {(profile.BattlesOnMap ? profile.General : "formula")} {result} turn {turn} cities {cities} peak {Math.Max(peak, cities)} every 60 turns [{string.Join(' ', held)}] battles {seat.BattlesWon}/{seat.Battles} "
                + $"faults {seat.Faults} lost clicks {table.Pilot.General?.Lost}/{table.Pilot.General?.Orders} {clock.Elapsed.TotalSeconds:0} s | {table.End}");

            if (record is not null)
            {
                string fingerprint = record.Orders;
                bool playedAgain = won || verifyAll;
                string? difference = null;
                if (playedAgain)
                {
                    var replay = NewTable();
                    difference = record.Play(replay);
                    if (difference is null && won && (replay.End != table.End || (replay.EndTurnNumber ?? replay.Pilot.Seat.Turn) != turn
                        || replay.Pilot.Seat.Holds(replay.Pilot.Seat.Me) != cities))
                        difference = "another ending";
                }
                Console.WriteLine($"    given {fingerprint}, " + (playedAgain
                    ? $"played again from the record: {difference ?? $"the same in all {record.Turns} turns"}" : "not played again"));
                if (difference is not null) status = 1;
                if (won && difference is null) catalog?.Add(nation, seed, turn, cities, fingerprint, profile);
                if (expected is not null && (!won || expected.Turn != turn || expected.Towns != cities || expected.Fingerprint != fingerprint))
                {
                    Console.Error.WriteLine($"The result differs from saved winner {expected.Id}.");
                    status = 1;
                }
            }

            if (args.Contains("--refused"))
                foreach (var (what, count) in seat.Refused.OrderByDescending(r => r.Value).Take(20))
                    Console.WriteLine($"    {count,6} {what}");
        }

    return status;
}

static (long First, long Last) SeedRange(string? text, long first, long last)
{
    if (text is null) return (first, last);
    string[] parts = text.Split('-');
    if (parts.Length <= 2 && uint.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out uint low)
        && uint.TryParse(parts[^1], NumberStyles.None, CultureInfo.InvariantCulture, out uint high) && low <= high)
        return (low, high);
    throw new ArgumentException("seeds must be a nonnegative seed or an increasing FIRST-LAST range.");
}
