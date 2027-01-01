// Plays OpenIC2 without a screen, with the player's own copy of the original, by pressing its buttons at random.
//
//   OpenIC2.AppCheck ORIGINAL [--games N] [--first N] [--turns N] [--saves FOLDER] [--pictures FOLDER]
//   OpenIC2.AppCheck ORIGINAL --endings [--games N] [--first N] [--keep FOLDER] [--pictures FOLDER]
//   OpenIC2.AppCheck ORIGINAL --pairs [--joint-alliance]
//   OpenIC2.AppCheck ORIGINAL --opponent-activity
//   OpenIC2.AppCheck ORIGINAL --watch [--games N] [--first N] [--pictures FOLDER]
//
// With --watch the strategist plays the listed games in the window without pauses and checks their end turns and city counts.
// A shorter run tests the controls of the Watch bar.
//
// With --endings the games run to each of their ends: all cities taken, twenty years over, conquered, overthrown, and deposed by an unpaid army. The
// player gets help that the rules do not give, but every order goes through the window.
//
// It looks for errors, windows that do not close, texts that do not fit, and saved games that change when they are loaded. What the rules do is checked
// elsewhere, by the harness. The pictures show the original's artwork: they are private and do not belong in the repository.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenIC2.App;
using OpenIC2.Engine;

int Option(string name, int otherwise) => Array.IndexOf(args, name) is >= 0 and var i ? int.Parse(args[i + 1]) : otherwise;
string? pictures = Array.IndexOf(args, "--pictures") is >= 0 and var p ? args[p + 1] : null;
AppBuilder.Configure<OpenApp>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
    .With(new FontManagerOptions
    {
        DefaultFamilyName = Look.BundledLetters,
        FontFamilyMappings = new Dictionary<string, FontFamily> { ["Book Antiqua"] = new(Look.BundledLetters) },
    }).SetupWithoutStarting();
OriginalFiles files = OriginalFiles.Open(args[0]);
if (args.Contains("--watch")) return WatchCheck.Run(files, Option("--first", 0), Option("--games", WatchedGame.All.Length), pictures);
if (args.Contains("--opponent-activity"))
{
    new RandomPlayer(files, 0, null, [], hurry: false).CheckOpponentActivity();
    return 0;
}
if (args.Contains("--pairs"))
{
    if (args.Contains("--joint-alliance"))
    {
        foreach (var (id, seed) in (ReadOnlySpan<(string, uint)>)
            [("galatia-bithynia", 171), ("illyria-greece", 157), ("dacia-thracia", 165), ("dacia-thracia", 171)])
        {
            PairScenario scenario = PairScenario.All.Single(pair => pair.Id == id);
            new RandomPlayer(files, 0, null, []).CheckPair(files, scenario, seed);
        }
    }
    else
    {
        foreach (PairScenario scenario in PairScenario.All)
            new RandomPlayer(files, 0, null, []).CheckPair(files, scenario);
    }
    return 0;
}
string[] saves = Array.IndexOf(args, "--saves") is >= 0 and var s
    ? [.. Directory.EnumerateFiles(args[s + 1], "*", SearchOption.AllDirectories).Where(f => f.EndsWith(".sav", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal)] : [];
int first = Option("--first", 0), games = Option("--games", 4), failures = 0;
var seen = new SortedDictionary<string, int>();
for (int game = first; game < first + games; game++)
{
    var player = new RandomPlayer(files, game, pictures is not null && game == first ? pictures : null, seen);
    try
    {
        if (args.Contains("--endings"))
        {
            player.End(game, Array.IndexOf(args, "--keep") is >= 0 and var k ? args[k + 1] : null);
            continue;
        }
        if (saves.Length > 0) player.Open(saves[game % saves.Length]);
        player.Play(Option("--turns", 10));
    }
    catch (Exception e)
    {
        failures++;
        Console.WriteLine($"FAIL game {game}, {player.Doing}: {e.GetType().Name} {e.Message}\n{string.Join('\n', (e.StackTrace ?? "").Split('\n').Where(l => l.Contains("OpenIC2")).Take(6))}");
    }
}
Console.WriteLine($"{(failures == 0 ? "ok  " : "FAIL")} window: {games - failures}/{games} games");
Console.WriteLine(string.Join(", ", seen.Select(e => $"{e.Key} {e.Value}")));
return failures == 0 ? 0 : 1;

/// <summary>One game with random orders.</summary>
sealed class RandomPlayer
{
    private static readonly string[] Orders = ["mn_Showcities", "mn_Showcapital", "mn_Showarmies", "mn_Showfleets", "mn_Showall", "mn_Allmercs", "sb_areatog", "mn_News",
        "sb_Pols", "sb_Tax", "sb_Balance", "sb_Newunit", "sb_Newunit", "sb_Newfleet", "mn_Findcity", "mn_About", "mn_Helptopics", "mn_Showhints", "sb_Carthage", "sb_Gaul", "sb_Allnations"];
    private readonly Random random;
    private readonly SortedDictionary<string, int> seen;
    private readonly MainView view;
    private readonly Window window;
    private readonly DispatcherTimer timer;
    private readonly string? pictures;
    private readonly string folder = Directory.CreateTempSubdirectory("openic2").FullName;
    private Exception? error;
    private InnerWindow? answering;
    private int presses;
    private bool posted;

    public string Doing { get; private set; } = "start";

    public RandomPlayer(OriginalFiles files, int game, string? pictures, SortedDictionary<string, int> seen, bool hurry = true)
    {
        (random, this.seen, this.pictures) = (new Random(game), seen, pictures);
        view = new MainView(files, new Settings(Speed: game % 3 * 2, FastBattles: game % 4 >= 2, ComputerBattlesOnMap: game % 8 >= 4, Fixes: (Fixes)(game % 2 == 0 ? 0 : new Random(game).Next(2048))), Path.Combine(folder, "settings.json")) { Seed = (uint)game, Hurry = hurry };
        window = new Window { Width = 1100, Height = 760, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        timer = new DispatcherTimer(TimeSpan.FromMilliseconds(1), DispatcherPriority.Background, (_, _) =>
        {
            // Posted, because a press can open another window, and a timer does not tick again within its own tick.
            if (posted) return;
            posted = true;
            Dispatcher.UIThread.Post(Answer, DispatcherPriority.Background);
        });
        timer.Start();
    }

    private GameMemory M => view.Memory;
    private int Nation0 => Nation.At(M.I16(Addresses.CurrentNation));

    /// <summary>Opens a saved game of the original, and lets a player join if nobody plays.</summary>
    public void Open(string save)
    {
        Doing = "open a saved game";
        view.LoadGame(save);
        Count(view.Battlefield is null ? "saved games" : "saved battles");
        After();
        for (int i = 0; i < 20 && !view.Game.AnyHuman; i++) Do("mn_Newplayer");
    }

    public void Play(int turns)
    {
        while (!view.Game.AnyHuman) Do("mn_Newgame");
        for (int turn = 0; turn < turns && view.Game.AnyHuman; turn++)
        {
            for (int i = 0; i < 25 && view.Game.AnyHuman; i++) Act();
            if (view.Battlefield is null) CheckSave();
            Do("sb_Endturn");
        }
        Fight();
        ReadHelp();
        timer.Stop();
        window.Close();
        Directory.Delete(folder, true);
    }

    public void CheckPair(OriginalFiles files, PairScenario scenario, uint? jointSeed = null)
    {
        StartPair(scenario, jointSeed);

        int[] pair = [scenario.First, scenario.Second];
        int[] humans = [.. Enumerable.Range(0, Addresses.NationCount).Where(n => M.U8(Nation.At(n) + Nation.Human) != 0)];
        if (!humans.SequenceEqual(pair.Order()) || scenario.StartingRelation(M) != Relation.Alliance)
            throw new InvalidOperationException("The selected campaign did not start with the expected allied seats.");
        if (M.JointAlliance != (jointSeed.HasValue ? scenario : null))
            throw new InvalidOperationException("The selected alliance rule was not applied.");
        var expected = new GameMemory();
        GameFiles.LoadData(expected, new MemoryStream(files.Data));
        uint openingSeed = jointSeed ?? scenario.Seed;
        expected.SetU32(Addresses.RandomSeed, openingSeed);
        new Game(expected, new NoGameEvents()).InitialiseNewGame(600, 0);
        const int seatsBytes = Addresses.NationCount * sizeof(short);
        if (!expected.At(Addresses.SeatOrder, seatsBytes).SequenceEqual(M.At(Addresses.SeatOrder, seatsBytes)))
            throw new InvalidOperationException($"The opening seat order differs from seed {openingSeed}.");
        int first = M.I16(Addresses.CurrentNation);
        Do("sb_Endturn");
        int second = M.I16(Addresses.CurrentNation);
        if (!pair.Contains(first) || !pair.Contains(second) || first == second)
            throw new InvalidOperationException("The other player did not get their turn.");
        M.SetI16(Nation.At(first) + Nation.Unity, 399);
        Do("sb_Endturn");
        if (M.U8(Nation.At(first) + Nation.Human) != 0 || !view.Game.AnyHuman || M.I16(Addresses.CurrentNation) != second)
            throw new InvalidOperationException("The remaining player did not retain their seat.");
        Console.WriteLine($"ok   {scenario.Id} seed {openingSeed}: allied seats, turn handoff and continuation after losing a seat");
        timer.Stop();
        window.Close();
        Directory.Delete(folder, true);
    }

    private void StartPair(PairScenario scenario, uint? jointSeed = null)
    {
        Doing = scenario.Title;
        decided = true;
        Menu menu = view.GetVisualDescendants().OfType<Menu>().Single();
        MenuItem choices = menu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Two seats"));
        string title = scenario.Title;
        if (jointSeed is uint seed)
        {
            choices = choices.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Joint alliance"));
            title = $"{title} · Seed {seed}";
        }
        MenuItem entry = choices.Items.OfType<MenuItem>().Single(item => Equals(item.Header, title));
        entry.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        After();

    }

    public void CheckOpponentActivity()
    {
        StartPair(PairScenario.All.Single(pair => pair.Id == "dacia-thracia"), 165);
        view.SetSpeed(4);
        int paints = 0;
        view.UnitMap.Painted += () =>
        {
            if (M.U8(Nation0 + Nation.Human) != 0 || !view.UnitMap.IsEffectivelyVisible || view.UnitMap.Framed.Count == 0) return;
            if (view.UnitMap.IsHitTestVisible) throw new InvalidOperationException("The opponent map accepted player input.");
            paints++;
        };

        // Look where a computer army is already positioned, then let its turn play.
        for (int turn = 0; turn < 4 && paints == 0; turn++)
        {
            int army = Enumerable.Range(0, M.I16(Addresses.ArmyCount)).Select(Army.At)
                .First(a => M.I16(a + Army.Owner) is >= 0 and var owner && M.U8(Nation.At(owner) + Nation.Human) == 0);
            view.Game.CentreOn(M.I16(army + Army.X), M.I16(army + Army.Y), (int)view.UnitMap.Width, (int)view.UnitMap.Height);
            view.UnitMap.Restore();
            int viewer = Nation0;
            (short x, short y) = (M.I16(viewer + Nation.MapX), M.I16(viewer + Nation.MapY));
            Do("sb_Endturn");
            if ((M.I16(viewer + Nation.MapX), M.I16(viewer + Nation.MapY)) != (x, y))
                throw new InvalidOperationException("Opponent playback changed the player's map position.");
            if (!view.UnitMap.IsHitTestVisible || M.U8(Nation0 + Nation.Human) == 0)
                throw new InvalidOperationException("The next player did not regain the map.");
        }
        if (paints == 0) throw new InvalidOperationException("No computer activity was shown on the map.");
        Console.WriteLine($"ok   opponent activity was highlighted on {paints} map updates and player input returned");
        timer.Stop();
        window.Close();
        Directory.Delete(folder, true);
    }

    private static readonly string[] Endings = ["You have conquerred the Mediterranean", "You have reached the end of your allotted 20 years", "Your nation has been conquerred by",
        "Your unpopularity has forced", "Your army have deposed you"];
    private bool decided;           // presses the button that goes on, not one at random
    private readonly List<string> endings = [];

    /// <summary>With the fix for spelling a text can differ.</summary>
    private string Fixed(string text) => (view.Game.Fixes & Fixes.Spelling) != 0 ? text.Replace("conquerred", "conquered") : text;

    /// <summary>Plays a game to one of its ends. The computer has played the years before.</summary>
    public void End(int number, string? keep)
    {
        int ending = number % Endings.Length;
        int player = Later(number, ending == 0 ? 10 + number % 50 : 1 + number % 7);
        decided = true;
        if (M.I16(Addresses.CurrentNation) != player || !view.Game.AnyHuman) throw new InvalidOperationException("the player has no turn");
        if (ending == 1) M.SetI16(Addresses.Year, 251);
        int turn = 0;
        for (; turn < 400 && endings.Count == 0; turn++)
        {
            Help(player, ending);
            if (ending == 0) Conquer(player);
            if (turn % 10 == 0) CheckSave();
            if (keep is not null && turn % 5 == 0 && view.Game.AnyHuman)
            {
                Directory.CreateDirectory(keep);
                view.SaveGame(Path.Combine(keep, $"{number}-{turn}.sav"));
            }
            if (endings.Count == 0) Do("sb_Endturn");
        }
        // Who is to be conquered may lose another city first, and be overthrown for that.
        if (ending == 2 && endings is [var end] && end.StartsWith(Endings[3], StringComparison.Ordinal)) ending = 3;
        if (endings.Count != 1 || !endings[0].StartsWith(Fixed(Endings[ending]), StringComparison.Ordinal))
            throw new InvalidOperationException($"after {turn} turns the game should end with \"{Endings[ending]}\", but: {string.Join(" / ", endings)}");
        if (view.Game.AnyHuman) throw new InvalidOperationException("the player still plays");
        if (view.Battlefield is not null) throw new InvalidOperationException("a battle is left over");
        int cities = M.I16(Nation.At(player) + Nation.Cities);
        if (ending == 0 && cities != City.Count) throw new InvalidOperationException($"only {cities} cities");
        Console.WriteLine($"game {number}: \"{endings[0]}\" after {turn} turns, {cities} cities");
        Picture("after the end");

        // The program goes on: a new game can be played.
        decided = false;
        Play(2);
    }

    /// <summary>A game the computer has played for some years, in which its largest nation now has a player.</summary>
    private int Later(int seed, int years)
    {
        var memory = new GameMemory();
        M.Image.CopyTo(memory.Image);
        var game = new Game(memory, new NoGameEvents());
        memory.SetU32(Addresses.RandomSeed, (uint)seed * 7919 + 1);
        game.InitialiseNewGame(600, 0);
        for (int round = 0; round < years * 24; round++)
        {
            byte[] before = memory.Image.ToArray();
            for (uint attempt = 1; ; attempt++)
                try
                {
                    game.PlayRound();
                    break;
                }
                catch (DivideByZeroException) when (attempt < 20)
                {
                    before.CopyTo(memory.Image);
                    memory.SetU32(Addresses.RandomSeed, memory.U32(Addresses.RandomSeed) + attempt * 104729);
                }
        }
        int player = Enumerable.Range(0, Addresses.NationCount)
            .Where(n => memory.I16(Nation.At(n) + Nation.Unity) > 0).MaxBy(n => memory.I16(Nation.At(n) + Nation.Cities));
        memory.SetI16(Addresses.Year, 268);         // the player starts late, but has time
        memory.SetI16(Addresses.CurrentNation, player);
        memory.SetU8(Nation.At(player) + Nation.Human, 1);
        string file = Path.Combine(folder, "later.sav");
        using (FileStream stream = File.Create(file)) GameFiles.SaveGame(memory, stream, new WindowPlacement(0, 0, 600, 800));
        view.LoadGame(file);
        After();
        return player;
    }

    /// <summary>What the rules would not give: money and content people for the conqueror, and trouble for those who are to fall.</summary>
    private void Help(int player, int ending)
    {
        int n = Nation.At(player);
        if (ending is 0 or 1)
        {
            M.SetI32(n + Nation.Treasury, 500_000);
            M.SetI16(n + Nation.Unity, 900);
        }
        else if (ending == 2)
        {
            // At war with everybody, unloved, and with strong armies at the walls of the capital.
            M.SetI16(n + Nation.Unity, 410);
            M.SetI32(n + Nation.Treasury, 5000);
            for (int other = 0; other < Addresses.NationCount; other++)
                if (other != player)
                {
                    M.SetI16(n + Nation.Relations + other * 2, Relation.War);
                    M.SetI16(Nation.At(other) + Nation.Relations + player * 2, Relation.War);
                }
            int capital = M.I16(n + Nation.Capital);
            M.SetI16(City.At(capital) + City.Fort, 0);
            M.SetI16(City.At(capital) + City.Loyalty, 10);
            int[] foreign = [.. Enumerable.Range(0, M.I16(Addresses.ArmyCount)).Where(a => M.I16(Army.At(a) + Army.Owner) != player && M.I16(Army.At(a) + Army.Owner) >= 0 && M.I16(Army.At(a) + Army.Cell) >= 0)];
            foreach ((int a, (int City, int X, int Y) place) in foreign.Zip(PlacesNextTo(capital))) Bring(a, place.X, place.Y);
        }
        else if (ending == 3) M.SetI16(n + Nation.Unity, 300);
        else M.SetI32(n + Nation.Treasury, -2_000_000);
    }

    /// <summary>Brings strong armies next to foreign cities and attacks them on the map.</summary>
    private void Conquer(int player)
    {
        for (int attack = 0; attack < 12 && endings.Count == 0; attack++)
        {
            int[] own = [.. Enumerable.Range(0, M.I16(Addresses.ArmyCount)).Where(a => M.I16(Army.At(a) + Army.Owner) == player && M.I16(Army.At(a) + Army.Cell) >= 0)];
            if (own.Length == 0)
            {
                // All armies are lost: one of the others changes sides.
                int deserter = Enumerable.Range(0, M.I16(Addresses.ArmyCount)).FirstOrDefault(a => M.I16(Army.At(a) + Army.Owner) >= 0 && M.I16(Army.At(a) + Army.Cell) >= 0, -1);
                if (deserter < 0) return;
                M.SetI16(Army.At(deserter) + Army.Owner, player);
                M.SetI16(Square(M.I16(Army.At(deserter) + Army.X), M.I16(Army.At(deserter) + Army.Y)), MapCode.FirstArmy + player);
                own = [deserter];
            }
            var all = Enumerable.Range(0, City.Count).Where(c => M.I16(City.At(c) + City.Owner) != player).SelectMany(PlacesNextTo).ToArray();
            if (all.Length == 0) return;
            var to = all[random.Next(all.Length)];
            Bring(own[random.Next(own.Length)], to.X, to.Y);
            Click(to.X, to.Y, false);
            Click(M.I16(City.At(to.City) + City.X), M.I16(City.At(to.City) + City.Y), false);
        }
    }

    private static int Square(int x, int y) => Addresses.Map + x * Addresses.MapColumnBytes + y * 2;

    /// <summary>Free land around a city.</summary>
    private IEnumerable<(int City, int X, int Y)> PlacesNextTo(int c) =>
        from dx in (int[])[-1, 0, 1]
        from dy in (int[])[-1, 0, 1]
        let x = M.I16(City.At(c) + City.X) + dx
        let y = M.I16(City.At(c) + City.Y) + dy
        where x is > 0 and < Addresses.MapWidth && y is > 0 and < Addresses.MapHeight && MapCode.IsLand(M.I16(Square(x, y)))
        select (c, x, y);

    /// <summary>Puts an army on free land and makes it strong.</summary>
    private void Bring(int a, int x, int y)
    {
        int army = Army.At(a), from = Square(M.I16(army + Army.X), M.I16(army + Army.Y));
        short sign = M.I16(from);
        M.SetI16(from, M.I16(army + Army.Cell));
        M.SetI16(army + Army.Cell, M.I16(Square(x, y)));
        M.SetI16(army + Army.X, x);
        M.SetI16(army + Army.Y, y);
        M.SetI16(Square(x, y), sign);
        M.SetI16(army + Army.Moves, 20);
        M.SetI16(army + Army.Supplies, 900);
        M.SetI16(army + Army.Money, 900);
        for (int u = 0; u < 9; u++)
        {
            M.SetI16(Army.UnitAt(a, u) + Unit.Type, 1);
            M.SetI16(Army.UnitAt(a, u) + Unit.Troops, 9000);
            M.SetI16(Army.UnitAt(a, u) + Unit.Quality, 90);
        }
    }

    /// <summary>Every page of the help must open.</summary>
    private void ReadHelp()
    {
        Doing = "help";
        for (int number = 1; number < 30; number++)
        {
            view.ShowHelp(number);
            Dispatcher.UIThread.RunJobs();
            Count("help " + view.Help!.Topic);
            Picture("help " + view.Help.Topic);
        }
    }

    private void Do(string name)
    {
        Doing = name;
        Count(name);
        view.Do(name);
        After();
    }

    private void Count(string what) => seen[what] = seen.GetValueOrDefault(what) + 1;

    private void After()
    {
        Dispatcher.UIThread.RunJobs();
        if (error is not null) throw new InvalidOperationException("in a window", error);
        if (view.Fault is { } fault and not DivideByZeroException) throw new InvalidOperationException("an order failed", fault);
        if (view.Modal is not null) throw new InvalidOperationException("a window stayed open");
        int maps = view.GetVisualDescendants().OfType<BattleView>().Count(b => b.IsEffectivelyVisible);
        if (maps != (view.Battlefield is null ? 0 : 1)) throw new InvalidOperationException($"{maps} battle maps are open");
        Fight();
    }

    private void Act()
    {
        int kind = random.Next(10);
        if (kind < 3) Do(Orders[random.Next(Orders.Length)]);
        else
        {
            // Mostly the player's own armies, fleets and cities, and then something next to them.
            var own = new List<(int X, int Y)>();
            for (int a = 0; a < M.I16(Addresses.ArmyCount); a++)
                if (M.I16(Army.At(a) + Army.Owner) == M.I16(Addresses.CurrentNation)) own.Add((M.I16(Army.At(a)), M.I16(Army.At(a) + 2)));
            for (int f = 0; f < M.I16(Addresses.FleetCount); f++)
                if (M.I16(Fleet.At(f) + Fleet.Owner) == M.I16(Addresses.CurrentNation)) own.Add((M.I16(Fleet.At(f)), M.I16(Fleet.At(f) + 2)));
            int city = City.At(M.I16(Nation0 + Nation.CityList + random.Next(Math.Max(1, (int)M.I16(Nation0 + Nation.Cities))) * 2));
            own.Add((M.I16(city + City.X), M.I16(city + City.Y)));
            var (x, y) = own[random.Next(own.Count)];
            Click(x, y, random.Next(6) == 0);
            for (int i = random.Next(4); i > 0 && view.Battlefield is null && view.Game.AnyHuman; i--)
            {
                if (random.Next(2) == 0)
                    Click(Math.Clamp(x + random.Next(-3, 4), 0, Addresses.MapWidth - 1), Math.Clamp(y + random.Next(-3, 4), 0, Addresses.MapHeight - 1), false);
                else if (view.UnitMap.Tools.All().OfType<Button>().Where(b => b.IsVisible).ToArray() is { Length: > 0 } buttons)
                {
                    Button chosen = buttons[random.Next(buttons.Length)];
                    Do(view.UnitMap.Tools.Form.Parts.First(p => view.UnitMap.Tools.Part<Control>(p.Name) == chosen).Name);
                }
            }
        }
        if (view.Game.AnyHuman && view.Battlefield is null && random.Next(6) == 0) view.Area.Click(random.Next(320), random.Next(30, 170));
        Picture($"play {random.Next(8)}");
    }

    private void Click(int x, int y, bool right)
    {
        Doing = $"click {x} {y}";
        Count("click");
        view.UnitMap.Click(x, y, right);
        After();
    }

    private bool fighting;

    private void Fight()
    {
        if (fighting) return;
        fighting = true;
        for (int i = 0; view.Battlefield is { } field; i++)
        {
            Doing = "battle";
            for (int click = 0; click < 12 && view.Battlefield == field; click++) field.Click(random.Next(Game.Battle.Width), random.Next(Game.Battle.Height), random.Next(4) == 0);
            string[] buttons = ["sb_unitmoves", "sb_friendlyunits", "sb_enemyunits", "sb_cancel", "sb_pauses", "sb_endturn", "sb_endturn", "sb_endturn", "sb_surrender", "sb_compgen"];
            string button = i > 40 ? "sb_compgen" : buttons[random.Next(buttons.Length)];
            Picture(button);
            Count("battle " + button);
            if (view.Battlefield == field) Press(field.Tools.Part<Button>(button));
            Dispatcher.UIThread.RunJobs();
            if (error is not null) throw new InvalidOperationException("in a battle", error);
            if (i > 60) throw new InvalidOperationException("a battle without end");
        }
        fighting = false;
    }

    private static void Press(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    /// <summary>Presses something in the window that waits for an answer. This runs while the game is waiting.</summary>
    private void Answer()
    {
        posted = false;
        if (view.Modal is not { } modal || error is not null) return;
        try
        {
            if (modal != answering)
            {
                (answering, presses) = (modal, 0);
                Count("window " + modal.Title.Trim());
                Picture("window " + modal.Title.Trim());
                Check(modal);
                if (modal.Inside is FormView form && form.All().OfType<TextBlock>().Any(t => t.Text?.StartsWith("The game is over for", StringComparison.Ordinal) == true))
                    endings.Add(form.All().OfType<TextBlock>().First(t => t.Text is { } text && Endings.Any(e => text.StartsWith(Fixed(e), StringComparison.Ordinal))).Text!);
            }
            foreach (CheckBox box in modal.GetVisualDescendants().OfType<CheckBox>().Where(b => b.IsEnabled))
                if (presses == 0 && random.Next(8) == 0) box.IsChecked = !(box.IsChecked ?? false);
            if (modal.GetVisualDescendants().OfType<CheckBox>().Where(b => b.IsEnabled).ToArray() is { Length: > 0 } nations && nations.All(b => b.IsChecked != true))
                nations[random.Next(nations.Length)].IsChecked = true;
            Button[] buttons = [.. modal.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible && b.IsEffectivelyEnabled)
                .Where(b => b.TemplatedParent is null)];
            string[] ends = ["OK", "Yes", "End turn", "No", "Cancel"];
            if (decided || presses++ > 12)
            {
                Press(buttons.OrderBy(b => Array.IndexOf(ends, b.Content as string) is >= 0 and var i ? i : 99).First());
                return;
            }
            foreach (ListBox list in modal.GetVisualDescendants().OfType<ListBox>())
                if (list.ItemCount > 0 && random.Next(2) == 0) list.SelectedIndex = random.Next(list.ItemCount);
            foreach (RadioButton radio in modal.GetVisualDescendants().OfType<RadioButton>().Where(r => r.IsEnabled))
                if (random.Next(60) == 0) Press(radio);
            foreach (Slider slider in modal.GetVisualDescendants().OfType<Slider>()) slider.Value = random.Next(0, 40);
            Press(buttons[random.Next(buttons.Length)]);
        }
        catch (Exception e)
        {
            error = e;
            Environment.FailFast($"{Doing}, window {modal.Title}: {e}");
        }
    }

    /// <summary>Texts must fit where the original had them.</summary>
    private void Check(InnerWindow modal)
    {
        if (modal.Inside is not FormView form) return;
        foreach (TextBlock label in form.All().OfType<TextBlock>().Where(l => l.IsVisible && l.Text is { Length: > 0 }))
        {
            label.Measure(Size.Infinity);
            label.InvalidateMeasure();
            var words = new Avalonia.Media.FormattedText(label.Text!, System.Globalization.CultureInfo.InvariantCulture, Avalonia.Media.FlowDirection.LeftToRight,
                new Avalonia.Media.Typeface(label.FontFamily, weight: label.FontWeight), label.FontSize, null);
            if (words.Width > label.Width + 3) Count($"too wide by {words.Width - label.Width:0} in {modal.Title.Trim()}: {label.Text!.Trim()}");
        }
    }

    private void CheckSave()
    {
        Doing = "save";
        string a = Path.Combine(folder, "a.sav"), b = Path.Combine(folder, "b.sav");
        view.Game.SelectNation(M.I16(Addresses.CurrentNation));         // opening a game starts with the player's own nation, as in the original
        view.SaveGame(a);
        view.LoadGame(a);
        After();
        view.SaveGame(b);
        byte[] one = File.ReadAllBytes(a), other = File.ReadAllBytes(b);
        if (!one.SequenceEqual(other))
            throw new InvalidOperationException($"a saved game changes when it is loaded and saved again, at {string.Join(' ', Enumerable.Range(0, Math.Min(one.Length, other.Length)).Where(i => one[i] != other[i]).Take(8))} of {one.Length}/{other.Length}");
    }

    private readonly HashSet<string> taken = [];

    private void Picture(string name)
    {
        if (pictures is null || !taken.Add(name)) return;
        Directory.CreateDirectory(pictures);
        timer.Stop();               // it would never leave the renderer a moment without work
        using WriteableBitmap? frame = window.CaptureRenderedFrame();
        timer.Start();
        frame?.Save(Path.Combine(pictures, name.Replace('?', ' ').Trim() + ".png"), new PngBitmapEncoderOptions());
    }
}
