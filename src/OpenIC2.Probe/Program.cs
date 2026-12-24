// Runs engine functions on request, so the harness can compare them with the original program.
// One JSON request per input line, one JSON reply per output line.
using System.Security.Cryptography;
using System.Text.Json;
using OpenIC2.Engine;

string? line;
while ((line = Console.ReadLine()) != null)
{
    using JsonDocument doc = JsonDocument.Parse(line);
    JsonElement q = doc.RootElement;
    Dictionary<string, object> reply = [];
    var m = new GameMemory();
    var log = new EventLog();
    var game = new Game(m, log);
    try
    {
        // A pattern in untouched memory shows any byte that one side writes and the other does not.
        int fill = Int("fill");
        for (int i = 0; fill >= 0 && i < m.Image.Length; i++) m.Image[i] = (byte)(fill + i * 7);
        uint seed = q.TryGetProperty("seed", out JsonElement s) ? s.GetUInt32() : 0;
        m.SetU32(Addresses.RandomSeed, seed);
        switch (q.GetProperty("op").GetString())
        {
            case "random":
                reply["values"] = q.GetProperty("limits").EnumerateArray().Select(x => DelphiRandom.Next(m, x.GetInt32())).ToArray();
                break;
            case "data":
                GameFiles.LoadData(m, Input("file"));
                break;
            case "game":
                WindowPlacement w = GameFiles.LoadGame(m, Input("file"));
                reply["window"] = new int[] { w.Left, w.Top, w.Height, w.Width };
                reply["loaded"] = Hash(m.Image);
                if (q.TryGetProperty("window", out JsonElement p))
                {
                    short[] v = p.EnumerateArray().Select(x => x.GetInt16()).ToArray();
                    w = new(v[0], v[1], v[2], v[3]);
                }
                Poke();
                var output = new MemoryStream();
                GameFiles.SaveGame(m, output, w);
                reply["saved"] = Hash(output.ToArray());
                break;
            case "new":
                GameFiles.LoadData(m, Input("file"));
                Poke();
                if (q.TryGetProperty("season", out JsonElement season))
                {
                    m.SetI16(Addresses.Season, season.GetInt32());
                    m.SetI16(Addresses.Week, Int("week"));
                    game.RefreshMercenaries();
                    game.MoveStorms();
                    game.RefreshMercenaries();
                    game.MoveStorms();
                }
                else game.InitialiseNewGame((short)Int("screen"), (short)Int("top"));
                break;
            case "orders":
                GameFiles.LoadData(m, Input("data"));
                GameFiles.LoadGame(m, Input("file"));
                m.SetU32(Addresses.RandomSeed, seed);
                Poke();
                var map = new MapSelection();
                List<object> steps = [];
                reply["steps"] = steps;
                reply["events"] = log.Entries;
                foreach (JsonElement o in q.GetProperty("orders").EnumerateArray())
                {
                    int A(int i) => o[i].GetInt32();
                    log.Answer = o[1].GetBoolean();
                    try
                    {
                        switch (o[0].GetString())
                        {
                            case "walk": game.MoveArmy(A(2), A(3), A(4)); break;
                            case "sail": game.MoveFleet(A(2), A(3), A(4)); break;
                            case "storm": game.AttackCity(A(2), A(3)); break;
                            case "fight": game.AttackArmy(A(2), A(3)); break;
                            case "sink": game.AttackFleet(A(2), A(3)); break;
                            case "embark": game.Embark(A(2), A(3)); break;
                            case "land": game.Disembark(A(2), A(3), A(4)); break;
                            case "peace": game.MakePeace(A(2), A(3)); break;
                            case "click": game.ClickOnMap(map, A(2), A(3), A(4) == 1); break;
                            case "join armies": game.JoinArmies(map); break;
                            case "join fleets": game.JoinFleets(map); break;
                            case "disband": game.DisbandArmy(map); break;
                            case "scuttle": game.ScuttleFleet(map); break;
                            default: throw new ArgumentException("unknown order");
                        }
                    }
                    catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException or DivideByZeroException)
                    {
                        reply["stopped"] = e.GetType().Name;
                        break;
                    }
                    steps.Add(new object[] { Hash(m.Image), map.X, map.Y, map.Code, map.City, map.Army, map.Fleet });
                }
                break;
            case "look":
                GameFiles.LoadData(m, Input("data"));
                GameFiles.LoadGame(m, Input("file"));
                m.SetU32(Addresses.RandomSeed, seed);
                Poke();
                var area = new AreaMap(game);
                List<object> looks = [];
                reply["steps"] = looks;
                try
                {
                    foreach (JsonElement o in q.GetProperty("orders").EnumerateArray())
                    {
                        int A(int i) => o[i].GetInt32();
                        List<int[]> seen = [];
                        IReadOnlyList<string>? texts = null;
                        void Marks(List<MapMark> marks) => seen.AddRange(marks.Select(k => new[] { k.X, k.Y, k.Picture, k.White ? 1 : 0 }));
                        switch (o[0].GetString())
                        {
                            case "nation": game.ShowNation(A(1)); break;
                            case "city": game.ShowCity(A(1), A(2)); break;
                            case "army": game.ShowArmy(A(1), A(2)); break;
                            case "fleet": game.ShowFleet(A(1), A(2)); break;
                            case "mercenaries": game.ShowMercenaries(A(1), A(2)); break;
                            case "army units": game.ShowArmyUnits(A(1), A(2)); break;
                            case "fleet units": game.ShowFleetUnits(A(1), A(2)); break;
                            case "view": game.SelectNation(A(1)); break;
                            case "mark": Marks(area.Show(A(1))); break;
                            case "mark all": Marks(area.ShowAll()); break;
                            case "mark city": Marks(area.ShowCity(A(1))); break;
                            case "repaint": Marks(area.Repaint()); break;
                            case "set": m.SetI16(A(1), A(2)); break;
                            case "balance": texts = game.BalanceSheet(); break;
                            case "falls":
                                m.SetI16(Addresses.FallenLeader, A(1));
                                texts = game.FallenLeaderReport();
                                break;
                            case "cities": texts = [.. game.CitiesOf(A(1)).Select(c => c.Name)]; break;
                            case "find" when game.CitiesOf(A(1)) is { Count: > 0 } cities:
                                int city = cities[A(2) % cities.Count].City;
                                game.CentreOnCity(city, A(3), A(4));
                                Marks(area.ShowCity(city));
                                break;
                            case "find": break;
                            case "leaders": game.SetLeaders([.. o[1].EnumerateArray().Select(n => n.GetString())]); break;
                            case "toggle": game.ToggleAreaMap(); area.Clear(); break;
                            case "centre": game.CentreMap(A(1), A(2), A(3), A(4), A(5), A(6)); break;
                            case "square": See(A(1), A(2), 0, 0); break;
                            case "map":
                                game.ScrollMap(A(1), A(2), A(3), A(4));
                                int nation = Nation.At(m.I16(Addresses.CurrentNation)), left = m.I16(nation + Nation.MapX), top = m.I16(nation + Nation.MapY);
                                for (int x = 0; x <= (A(3) - 15) / 32; x++)
                                    for (int y = 0; y <= (A(4) - 45) / 32; y++) See(left + x, top + y, x, y);
                                break;
                            default: throw new ArgumentException("unknown look");
                        }
                        void See(int x, int y, int column, int row)
                        {
                            if (game.TileAt(x, y) is { } t) seen.Add([column, row, (int)t.Set, t.Picture, t.Nation]);
                        }
                        looks.Add(new object[] { Hash(m.Image), Hash(texts is null ? JsonSerializer.SerializeToUtf8Bytes(seen) : JsonSerializer.SerializeToUtf8Bytes(texts, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping })),
                            string.Join(' ', area.Drawn.Select(d => $"{d.Kind},{d.Subject}")) });
                    }
                }
                catch (Exception e) when (e is ArgumentOutOfRangeException or DivideByZeroException or IndexOutOfRangeException)
                {
                    reply["stopped"] = e.GetType().Name;
                }
                break;
            case "dialog":
                GameFiles.LoadData(m, Input("data"));
                GameFiles.LoadGame(m, Input("file"));
                m.SetU32(Addresses.RandomSeed, seed);
                Poke();
                JsonElement chosen = q.GetProperty("select");
                var selection = new MapSelection { City = chosen[0].GetInt32(), Army = chosen[1].GetInt32(), Fleet = chosen[2].GetInt32() };
                List<object> views = [];
                reply["steps"] = views;
                reply["events"] = log.Entries;
                try
                {
                    Dialog? dialog = DialogRunner.Open(game, selection, q.GetProperty("open").GetString()!);
                    See();
                    foreach (JsonElement o in q.GetProperty("orders").EnumerateArray())
                    {
                        if (dialog is null || dialog.Closed) break;
                        log.Answer = o[1].GetBoolean();
                        DialogRunner.Press(dialog, o);
                        See();
                    }
                    void See() => views.Add(new object[]
                        { Hash(m.Image), DialogRunner.Describe(dialog), new[] { selection.City, selection.Army, selection.Fleet } });
                }
                catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException or DivideByZeroException or IndexOutOfRangeException)
                {
                    reply["stopped"] = e.GetType().Name + string.Concat((e.StackTrace ?? "").Split('\n').Take(9).Select(l => " < " + l.Split("Game.")[^1].Split('(')[0] + ":" + l.Split("line ")[^1].Trim()));
                }
                break;
            case "battle":
                GameFiles.LoadData(m, Input("data"));
                GameFiles.LoadGame(m, Input("file"));
                m.SetU32(Addresses.RandomSeed, seed);
                Poke();
                log.MostAsked = Int("asked");
                foreach (JsonElement t in q.GetProperty("take over").EnumerateArray()) log.TakeOverAt.Add(t.GetInt32());
                List<object> moves = [];
                reply["steps"] = moves;
                reply["events"] = log.Entries;
                try
                {
                    var battle = new BattleRunner(game);
                    foreach (JsonElement o in q.GetProperty("orders").EnumerateArray())
                    {
                        log.Answer = true;
                        moves.Add(new object?[] { battle.Do(o), Hash(m.Image), log.Entries.Count });
                    }
                }
                catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException or DivideByZeroException or IndexOutOfRangeException
                    or InvalidCastException or NullReferenceException)       // an order that makes no sense here
                {
                    reply["stopped"] = e.GetType().Name + string.Concat((e.StackTrace ?? "").Split('\n').Take(9).Select(l => " < " + l.Split("Game.")[^1].Split('(')[0] + ":" + l.Split("line ")[^1].Trim()));
                }
                break;
            case "recorded battle":
                GameFiles.LoadData(m, Input("data"));
                GameFiles.LoadGame(m, Input("file"));
                m.SetU32(Addresses.RandomSeed, seed);
                (List<int[]> differences, List<uint> seeds) = RecordedBattle.Play(m, game, log,
                    [.. q.GetProperty("turns").EnumerateArray().Select(t => t.GetString()!)], q.GetProperty("after").GetString());
                reply["differences"] = differences;
                reply["seeds"] = seeds;
                break;
            case "turns":
                GameFiles.LoadData(m, Input("data"));
                GameFiles.LoadGame(m, Input("file"));
                m.SetU32(Addresses.RandomSeed, seed);
                Poke();
                log.Player = game;
                log.Memory = m;
                if (q.TryGetProperty("capture", out JsonElement capture)) log.CaptureAt = (capture[0].GetInt32(), capture[1].GetString()!);
                List<object> turns = [];
                reply["steps"] = turns;
                reply["events"] = log.Entries;
                try
                {
                    var runner = new TurnRunner(game, m, log);
                    foreach (JsonElement o in q.GetProperty("orders").EnumerateArray())
                        turns.Add(new object?[] { runner.Do(o), Hash(TurnRunner.Comparable(m)), log.Entries.Count });
                }
                catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException or DivideByZeroException or IndexOutOfRangeException
                    or InvalidCastException or NullReferenceException or TurnRunner.TooLong)
                {
                    reply["stopped"] = e.GetType().Name + string.Concat((e.StackTrace ?? "").Split('\n').Take(9).Select(l => " < " + l.Split("Game.")[^1].Split('(')[0] + ":" + l.Split("line ")[^1].Trim()));
                }
                break;
            case "recorded turns":
                // The generator starts where the original's does: a new game is drawn when the program starts, and then dropped.
                GameFiles.LoadData(m, Input("data"));
                m.SetU32(Addresses.RandomSeed, seed);
                game.InitialiseNewGame(600, 0);
                uint started = m.U32(Addresses.RandomSeed);
                m.Image.Clear();
                GameFiles.LoadData(m, Input("data"));
                GameFiles.LoadGame(m, Input("file"));
                m.SetU32(Addresses.RandomSeed, started);
                Poke();
                List<int[]> compared = [];
                List<int[]> noRoute = [];
                reply["no route"] = noRoute;
                reply["differences"] = compared;
                (log.Player, log.Memory) = (game, m);
                bool watch = q.GetProperty("watch").GetBoolean();
                foreach (JsonElement t in q.GetProperty("saves").EnumerateArray())
                {
                    if (watch) game.PlayRound();
                    else game.EndTurn();
                    // Whoever made the recordings let the computer lead the player's battles, and refused every offer of peace.
                    while (m.U8(Addresses.InBattle) != 0) new TurnRunner(game, m, log).FinishBattle(peace: false);
                    compared.Add(RecordedBattle.Differences(m, t.GetString()!));
                    noRoute.Add([.. Enumerable.Range(0, m.I16(Addresses.FleetCount)).Where(f => m.I16(Fleet.At(f) + Fleet.RouteX) == -1)]);
                    if (compared[^1].Length > 200) break;
                }
                reply["events"] = log.Entries.GroupBy(e => e.Split(' ')[0]).ToDictionary(g => g.Key, g => g.Count());
                break;
            case "weeks":
                GameFiles.LoadData(m, Input("data"));
                GameFiles.LoadGame(m, Input("file"));
                m.SetU32(Addresses.RandomSeed, seed);
                Poke();
                foreach (JsonElement r in q.GetProperty("relations").EnumerateArray())
                    game.SetRelation(r[0].GetInt32(), r[1].GetInt32(), r[2].GetInt16());
                List<string> states = [];
                for (int i = Int("turns"); i > 0; i--)
                {
                    game.AdvanceCalendar();
                    states.Add(Hash(m.Image));
                }
                reply["states"] = states;
                reply["events"] = log.Entries;
                break;
            default:
                throw new ArgumentException("unknown op");
        }
        reply["state"] = Hash(m.Image);
        if (q.TryGetProperty("dump", out JsonElement dump)) File.WriteAllBytes(dump.GetString()!, m.Image.ToArray());
    }
    catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException)
    {
        reply = new() { ["error"] = e.Message };
    }
    Console.WriteLine(JsonSerializer.Serialize(reply));
    Console.Out.Flush();

    // Words to change first, as [address, value] pairs.
    void Poke()
    {
        if (!q.TryGetProperty("words", out JsonElement words)) return;
        foreach (JsonElement w in words.EnumerateArray()) m.SetI16(w[0].GetInt32(), w[1].GetInt32());
    }
    int Int(string name) => q.GetProperty(name).GetInt32();
    MemoryStream Input(string name) => new(File.ReadAllBytes(q.GetProperty(name).GetString()!));
}

static string Hash(ReadOnlySpan<byte> data) => Convert.ToHexStringLower(SHA256.HashData(data));

/// <summary>Records requests in the form the harness records the original's calls.</summary>
sealed class EventLog : IGameEvents
{
    public List<string> Entries { get; } = [];
    public void PlaySound(int number) => Entries.Add($"sound {number}");
    public HashSet<int> TakeOverAt { get; init; } = [];
    private int asked;
    public void Pause(int tenths) => Entries.Add($"pause {tenths}");
    public Action? OnTurnEnd { get; set; }
    public void BattleTurnEnds()
    {
        Entries.Add("turn ends");
        OnTurnEnd?.Invoke();
    }
    /// <summary>The original was not asked more often than this. A port that is has gone astray, and might never stop.</summary>
    public int MostAsked { get; set; } = int.MaxValue;
    public bool TakeOver() => asked >= MostAsked || TakeOverAt.Contains(asked++);
    public void BattleEnds() => Entries.Add("battle ends");
    public void NationEnabled(int nation) => Entries.Add($"enabled {nation}");
    public void NationDisabled(int nation) => Entries.Add($"disabled {nation}");
    public void RefreshWindows() => Entries.Add("refresh");
    public void HumanLeaderFalls(int nation)
    {
        Entries.Add($"falls {nation}");
        Player?.LeaveToComputer();
    }
    public bool Answer { get; set; } = true;
    /// <summary>With a game the log also does what the original's windows would do.</summary>
    public Game? Player { get; set; }
    public GameMemory? Memory { get; set; }

    /// <summary>An event at which to write the state to a file, to find out what differs.</summary>
    public (int Event, string File) CaptureAt { get; set; } = (-1, "");
    public int MostEvents { get; set; } = 200_000;
    public void TurnStarts()
    {
        if (Player is null) return;
        if (Entries.Count == CaptureAt.Event) File.WriteAllBytes(CaptureAt.File, TurnRunner.Comparable(Memory!));
        Entries.Add($"title {Player.TurnTitle} {Convert.ToHexStringLower(SHA256.HashData(TurnRunner.Comparable(Memory!)))[..12]}");
        if (Entries.Count > MostEvents) throw new TurnRunner.TooLong();
    }
    public void StartBattle()
    {
        Entries.Add("battle");
        Player?.OpenBattle();
    }
    public void Refuse(string message) => Entries.Add("refuse " + message);
    public bool Confirm(string question)
    {
        Entries.Add("confirm " + question);
        return Answer;
    }
}
