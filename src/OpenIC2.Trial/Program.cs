// A trial: can the strategist win under the original's rules? See docs/strategist-trial.md.
//
//   OpenIC2.Trial DATA --nations ptolemaic,seleucid --seeds 1-10 [--battles map|formula] [--general focus3|focus2|computer] [--sight player|exact]
//       [--planning standard|conservative] [--others formula|map] [--fixes none|all] [--turns N] [--trace FILE] [--refused]
//       [--arm baseline|caution|roles|both|specialists|combined|zero|one] [--no-council] [--verify] [--verify-all]
//
//   OpenIC2.Trial DATA --arena FILE [--times N]    what a unit of each type adds to a small army on the battle map
//   OpenIC2.Trial DATA --exchanges FILE --traces FOLDER    the same soldiers before and after the exchanges in these traces
using System.Diagnostics;
using OpenIC2.Engine;
using OpenIC2.Strategy;
using OpenIC2.Trial;

string Option(string name, string otherwise) => Array.IndexOf(args, name) is >= 0 and var i ? args[i + 1] : otherwise;
byte[] data = File.ReadAllBytes(args[0]);
string[] names = ["rome", "carthage", "seleucid", "ptolemaic", "macedonia", "numidia", "gaul", "greece", "celtiberia", "illyria", "dacia", "bithynia", "galatia", "armenia", "media", "thracia"];
if (Option("--arena", "") is { Length: > 0 } results)
{
    Arena.Run(data, results, int.Parse(Option("--times", "1")));
    return;
}
if (Option("--exchanges", "") is { Length: > 0 } fought)
{
    Arena.Exchanges(data, Directory.EnumerateFiles(Option("--traces", "."), "*.trace", SearchOption.AllDirectories).Order(StringComparer.Ordinal), fought);
    return;
}
if (args.Contains("--scenario-openings"))
{
    PairCampaign.Openings(data);
    return;
}
int[] range = [.. Option("--seeds", "1").Split('-').Select(int.Parse)];
int turns = int.Parse(Option("--turns", "480"));
bool map = Option("--battles", "map") == "map";
string general = Option("--general", "focus3");
var manner = new Manner(Option("--planning", "standard") == "conservative", general switch { "focus3" => 3, "focus2" => 2, "computer" => 0, _ => throw new ArgumentException(general) },
    Option("--sight", "player") == "exact", Option("--arm", "baseline"), Council: !args.Contains("--no-council"));
bool verify = args.Contains("--verify");
if (Option("--scenario", "") is { Length: > 0 } scenarioId)
{
    PairScenario scenario = PairScenario.All.FirstOrDefault(pair => pair.Id == scenarioId)
        ?? throw new ArgumentException($"Unknown two-seat scenario: {scenarioId}");
    if (!args.Contains("--seeds")) range = [(int)scenario.Seed];
    if (!map || Option("--others", "formula") != "formula")
        throw new ArgumentException("Two-seat scenarios use battle maps for player battles and strength for computer battles.");
    Fixes fixes = Option("--fixes", "none") == "all" ? Fixes.All : Fixes.None;
    for (int seed = range[0]; seed <= range[^1]; seed++)
        PairCampaign.Run(data, scenario, (uint)seed, manner, fixes, turns, verify, args.Contains("--joint-alliance"));
    return;
}

foreach (string nation in Option("--nations", "ptolemaic").Split(','))
    for (int seed = range[0]; seed <= range[^1]; seed++)
    {
        var clock = Stopwatch.StartNew();
        Table NewTable() => new(data, (uint)seed, Array.IndexOf(names, nation), map, Option("--others", "formula") == "map", manner, Option("--fixes", "none") == "all" ? OpenIC2.Engine.Fixes.All : OpenIC2.Engine.Fixes.None);
        var table = NewTable();
        var record = verify ? new Replay() : null;
        record?.Record(table);
        using TextWriter? trace = Option("--trace", "") is { Length: > 0 } file ? new StreamWriter(file) : null;
        table.Pilot.Reasons = trace;
        table.Fight();
        PlayerSeat seat = table.Pilot.Seat;
        var held = new List<int>();
        int peak = 0;
        bool stuck = false;
        while (!seat.Over && seat.Turn < turns && !stuck)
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
        string result = table.End.Contains("Mediterranean") ? "WON" : table.End.Contains("20 years") ? "time" : seat.Over ? "lost" : stuck ? "stuck" : "stopped";
        Console.WriteLine($"{nation} {seed} {(map ? general : "formula")} {result} turn {table.EndTurnNumber ?? seat.Turn} cities {cities} peak {Math.Max(peak, cities)} every 60 turns [{string.Join(' ', held)}] battles {seat.BattlesWon}/{seat.Battles} "
            + $"faults {seat.Faults} lost clicks {table.Pilot.General?.Lost}/{table.Pilot.General?.Orders} {clock.Elapsed.TotalSeconds:0} s | {table.End}");
        if (record is not null) Console.WriteLine($"    given {record.Orders}, " + (result == "WON" || args.Contains("--verify-all") ? $"played again from the record: {record.Play(NewTable()) ?? $"the same in all {record.Turns} turns"}" : "not played again"));
        if (args.Contains("--refused")) foreach (var (what, count) in seat.Refused.OrderByDescending(r => r.Value).Take(20)) Console.WriteLine($"    {count,6} {what}");
    }
