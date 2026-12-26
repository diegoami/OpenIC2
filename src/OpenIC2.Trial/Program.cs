// A trial: can the strategist of diegoami/imperial_conquest_2 win under the original's rules?
//
//   OpenIC2.Trial DATA --nations ptolemaic,seleucid --seeds 1-10 [--battles map|formula] [--general computer|focus2|focus3] [--sight player|exact] [--planning standard|conservative] [--others formula|map] [--turns N] [--trace FILE]
using System.Diagnostics;
using IC2.Engine.Model;
using IC2.Engine.Serialization;
using IC2.Experiments;
using OpenIC2.Engine;
using OpenIC2.Trial;

string Option(string name, string otherwise) => Array.IndexOf(args, name) is >= 0 and var i ? args[i + 1] : otherwise;
byte[] data = File.ReadAllBytes(args[0]);
string[] names = ["rome", "carthage", "seleucid", "ptolemaic", "macedonia", "numidia", "gaul", "greece", "celtiberia", "illyria", "dacia", "bithynia", "galatia", "armenia", "media", "thracia"];
int[] range = [.. Option("--seeds", "1").Split('-').Select(int.Parse)];
int turns = int.Parse(Option("--turns", "480"));
bool map = Option("--battles", "map") == "map";
// The computer general goes with version 2 of the strategist; focus2 and focus3 are that project's own generals and go with version 3.
// They need the rules in FOLDER/data of its checkout.
string general = Option("--general", "computer");
Ruleset? rules = general == "computer" ? null : GameDataRepository.Load(Option("--data", "data")).Resolve("classical-mediterranean").Ruleset;

foreach (string nation in Option("--nations", "ptolemaic").Split(','))
    for (int seed = range[0]; seed <= range[^1]; seed++)
    {
        var clock = Stopwatch.StartNew();
        var seat = new OriginalSeat(data, (uint)seed, Array.IndexOf(names, nation), map) { Exact = Option("--sight", "player") == "exact", OthersOnMap = Option("--others", "formula") == "map" };
        bool careful = Option("--planning", "standard") == "conservative";     // that project's own variant
        StrategistSettings settings = careful ? new() { Credit = 0.55, HoldUnity = 790 } : new();
        using TextWriter? trace = Option("--trace", "") is { Length: > 0 } file ? new StreamWriter(file) : null;
        var player = new Strategist(settings, focusPlanning: rules is not null) { Trace = trace, UseFocusV3 = general == "focus3", Preservation = careful ? ArmyPreservation.Conservative : ArmyPreservation.Standard };
        if (rules is not null) seat.General = new GuestGeneral(general == "focus3", rules);
        // The original wants the answer to an offer of peace at once.
        seat.WantsPeace = other => player.AcceptBattlePeace(seat.NameOf(other), seat.Unity);
        var place = new IC2.Experiments.Seat(seat, "", seat.NationId, seat.Order);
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
        Console.WriteLine($"{nation} {seed} {(map ? general : "formula")} {result} turn {seat.Turn} cities {cities} peak {Math.Max(peak, cities)} every 60 turns [{string.Join(' ', held)}] battles {seat.BattlesWon}/{seat.Battles} "
            + $"faults {seat.Faults} lost clicks {seat.General?.Lost}/{seat.General?.Orders} {clock.Elapsed.TotalSeconds:0} s | {seat.End}");
        if (args.Contains("--refused")) foreach (var (what, count) in seat.Refused.OrderByDescending(r => r.Value).Take(20)) Console.WriteLine($"    {count,6} {what}");
    }
