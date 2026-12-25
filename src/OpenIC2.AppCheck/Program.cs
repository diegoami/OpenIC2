// Plays OpenIC2 without a screen, with the player's own copy of the original, by pressing its buttons at random.
//
//   OpenIC2.AppCheck ORIGINAL [--games N] [--first N] [--turns N] [--saves FOLDER] [--pictures FOLDER]
//
// It looks for errors, windows that do not close, texts that do not fit, and saved games that change when they are loaded. What the rules do is checked
// elsewhere, by the harness. The pictures show the original's artwork: they are private and do not belong in the repository.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenIC2.App;
using OpenIC2.Engine;

int Option(string name, int otherwise) => Array.IndexOf(args, name) is >= 0 and var i ? int.Parse(args[i + 1]) : otherwise;
string? pictures = Array.IndexOf(args, "--pictures") is >= 0 and var p ? args[p + 1] : null;
AppBuilder.Configure<OpenApp>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting();
OriginalFiles files = OriginalFiles.Open(args[0]);
string[] saves = Array.IndexOf(args, "--saves") is >= 0 and var s
    ? [.. Directory.EnumerateFiles(args[s + 1], "*", SearchOption.AllDirectories).Where(f => f.EndsWith(".sav", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal)] : [];
int first = Option("--first", 0), games = Option("--games", 4), failures = 0;
var seen = new SortedDictionary<string, int>();
for (int game = first; game < first + games; game++)
{
    var player = new RandomPlayer(files, game, pictures is not null && game == first ? pictures : null, seen);
    try
    {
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

    public RandomPlayer(OriginalFiles files, int game, string? pictures, SortedDictionary<string, int> seen)
    {
        (random, this.seen, this.pictures) = (new Random(game), seen, pictures);
        view = new MainView(files, new Settings(BattleSpeed: game % 3 * 2, Fixes: (Fixes)(game % 2 == 0 ? 0 : new Random(game).Next(1024))), Path.Combine(folder, "settings.json")) { Seed = (uint)game, Hurry = true };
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
            }
            foreach (CheckBox box in modal.GetVisualDescendants().OfType<CheckBox>().Where(b => b.IsEnabled))
                if (presses == 0 && random.Next(8) == 0) box.IsChecked = !(box.IsChecked ?? false);
            if (modal.GetVisualDescendants().OfType<CheckBox>().Where(b => b.IsEnabled).ToArray() is { Length: > 0 } nations && nations.All(b => b.IsChecked != true))
                nations[random.Next(nations.Length)].IsChecked = true;
            Button[] buttons = [.. modal.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible && b.IsEffectivelyEnabled)
                .Where(b => b.TemplatedParent is null)];
            string[] ends = ["OK", "Yes", "End turn", "No", "Cancel"];
            if (presses++ > 12)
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
