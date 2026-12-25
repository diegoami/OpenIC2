// A trial: can the strategist of diegoami/imperial_conquest_2 win under the original's rules?
//
//   OpenIC2.Trial DATA --nations ptolemaic,seleucid --seeds 1-10 [--battles map|formula] [--turns N] [--trace FILE]
using System.Diagnostics;
using System.Reflection;
using IC2.Experiments;
using OpenIC2.Engine;
using OpenIC2.Trial;

string Option(string name, string otherwise) => Array.IndexOf(args, name) is >= 0 and var i ? args[i + 1] : otherwise;
byte[] data = File.ReadAllBytes(args[0]);
string[] names = ["rome", "carthage", "seleucid", "ptolemaic", "macedonia", "numidia", "gaul", "greece", "celtiberia", "illyria", "dacia", "bithynia", "galatia", "armenia", "media", "thracia"];
int[] range = [.. Option("--seeds", "1").Split('-').Select(int.Parse)];
int turns = int.Parse(Option("--turns", "480"));
bool map = Option("--battles", "map") == "map";
FieldInfo aims = typeof(Strategist).GetField("_aims", BindingFlags.NonPublic | BindingFlags.Instance)!;

foreach (string nation in Option("--nations", "ptolemaic").Split(','))
    for (int seed = range[0]; seed <= range[^1]; seed++)
    {
        var clock = Stopwatch.StartNew();
        var seat = new OriginalSeat(data, (uint)seed, Array.IndexOf(names, nation), map);
        var settings = new StrategistSettings();
        using TextWriter? trace = Option("--trace", "") is { Length: > 0 } file ? new StreamWriter(file) : null;
        var player = new Strategist(settings) { Trace = trace };
        // The strategist answers an offer of peace at its next turn; the original wants the answer at once. The rule is its own.
        seat.WantsPeace = other => !(((List<string>)aims.GetValue(player)!).Take(1).Contains(seat.NameOf(other)) && seat.Memory.I16(Nation.At(seat.Me) + Nation.Unity) >= settings.HoldUnity);
        var place = new Seat(seat, "", seat.NationId, seat.Order);
        var held = new List<int>();
        int peak = 0;
        while (!seat.Over && seat.Turn < turns)
        {
            player.Turn(place);
            if (seat.Over) break;
            peak = Math.Max(peak, seat.Holds(seat.Me));
            if (seat.Turn % 60 == 0) held.Add(seat.Holds(seat.Me));
            seat.EndTurn();
        }
        int cities = seat.Holds(seat.Me);
        string result = seat.End.Contains("Mediterranean") ? "WON" : seat.End.Contains("20 years") ? "time" : seat.Over ? "lost" : "stopped";
        Console.WriteLine($"{nation} {seed} {(map ? "map" : "formula")} {result} turn {seat.Turn} cities {cities} peak {Math.Max(peak, cities)} every 60 turns [{string.Join(' ', held)}] battles {seat.BattlesWon}/{seat.Battles} "
            + $"faults {seat.Faults} {clock.Elapsed.TotalSeconds:0} s | {seat.End}");
        if (args.Contains("--refused")) foreach (var (what, count) in seat.Refused.OrderByDescending(r => r.Value).Take(20)) Console.WriteLine($"    {count,6} {what}");
    }
