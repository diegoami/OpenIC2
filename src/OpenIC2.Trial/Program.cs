// A trial: can the strategist win under the original's rules? See docs/strategist-trial.md.
//
//   OpenIC2.Trial DATA --nations ptolemaic,seleucid --seeds 1-10 [--battles map|formula] [--general focus3|focus2|computer] [--sight player|exact]
//       [--caution own|0..1] [--settings NAME=VALUE,...] [--others formula|map] [--turns N] [--trace FILE] [--refused]
using System.Diagnostics;
using OpenIC2.Strategy;
using OpenIC2.Trial;

string Option(string name, string otherwise) => Array.IndexOf(args, name) is >= 0 and var i ? args[i + 1] : otherwise;
byte[] data = File.ReadAllBytes(args[0]);
string[] names = ["rome", "carthage", "seleucid", "ptolemaic", "macedonia", "numidia", "gaul", "greece", "celtiberia", "illyria", "dacia", "bithynia", "galatia", "armenia", "media", "thracia"];
int[] range = [.. Option("--seeds", "1").Split('-').Select(int.Parse)];
int turns = int.Parse(Option("--turns", "480"));
bool map = Option("--battles", "map") == "map";
string general = Option("--general", "focus3");
var manner = new Manner(Option("--caution", "own") is var caution && caution == "own" ? null : double.Parse(caution, System.Globalization.CultureInfo.InvariantCulture), general switch { "focus3" => 3, "focus2" => 2, "computer" => 0, _ => throw new ArgumentException(general) },
    Option("--sight", "player") == "exact", Option("--settings", ""));

foreach (string nation in Option("--nations", "ptolemaic").Split(','))
    for (int seed = range[0]; seed <= range[^1]; seed++)
    {
        var clock = Stopwatch.StartNew();
        var table = new Table(data, (uint)seed, Array.IndexOf(names, nation), map, Option("--others", "formula") == "map", manner);
        using TextWriter? trace = Option("--trace", "") is { Length: > 0 } file ? new StreamWriter(file) : null;
        table.Pilot.Reasons = trace;
        PlayerSeat seat = table.Pilot.Seat;
        var held = new List<int>();
        int peak = 0;
        while (!seat.Over && seat.Turn < turns)
        {
            table.Pilot.PlayTurn();
            if (seat.Over) break;
            peak = Math.Max(peak, seat.Holds(seat.Me));
            if (seat.Turn % 60 == 0) held.Add(seat.Holds(seat.Me));
            seat.EndTurn();
        }
        int cities = seat.Holds(seat.Me);
        string result = table.End.Contains("Mediterranean") ? "WON" : table.End.Contains("20 years") ? "time" : seat.Over ? "lost" : "stopped";
        Console.WriteLine($"{nation} {seed} {(map ? general : "formula")} {result} turn {seat.Turn} cities {cities} peak {Math.Max(peak, cities)} every 60 turns [{string.Join(' ', held)}] battles {seat.BattlesWon}/{seat.Battles} "
            + $"faults {seat.Faults} lost clicks {table.Pilot.General?.Lost}/{table.Pilot.General?.Orders} {clock.Elapsed.TotalSeconds:0} s | {table.End}");
        if (args.Contains("--refused")) foreach (var (what, count) in seat.Refused.OrderByDescending(r => r.Value).Take(20)) Console.WriteLine($"    {count,6} {what}");
    }
