using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenIC2.App;
using OpenIC2.Engine;
using OpenIC2.Strategy;

/// <summary>Watches the strategist play in the program's window.</summary>
static class WatchCheck
{
    public static int Run(OriginalFiles files, int first, int games, string? pictures)
    {
        int failures = 0;
        void Expect(bool ok, string what)
        {
            if (!ok) failures++;
            Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}");
        }
        if (first == 0)
        {
            foreach (bool debug in (bool[])[false, true])
            {
                string empty = Directory.CreateTempSubdirectory("openic2").FullName;
                var view = new MainView(files, new Settings(), Path.Combine(empty, "settings.json"), debug);
                var shown = new Window { Width = 1100, Height = 760, Content = view };
                shown.Show();
                Dispatcher.UIThread.RunJobs();
                bool menu = view.GetVisualDescendants().OfType<MenuItem>().Any(i => i.Header is "Fixes");
                Expect(menu == debug && view.Game.Fixes == Fixes.All, $"{(debug ? "debug mode shows" : "without debug mode there is no")} menu Fixes, and all fixes are on");
                shown.Close();
                Directory.Delete(empty, true);
            }
            ChooseBest(files, Expect);
            LookOn(files, pictures, Expect);
            Conquests(files, pictures, Expect);
        }
        foreach (WatchedGame v in WatchedGame.All.Skip(first).Take(games))
        {
            string folder = Directory.CreateTempSubdirectory("openic2").FullName;
            var clock = Stopwatch.StartNew();
            (MainView view, Window window) = Open(files, folder, new Settings(Speed: 0), hurry: true);
            string end = "";
            int turn = 0, cities = 0;
            // The only window that waits for the player is the one at the end of the game.
            using var _ = DispatcherTimer.Run(() =>
            {
                if (view.Waits) Press(view.WatchBar.Wait);
                if (!view.Watching && view.Modal is { Inside: Canvas and not FormView } message)
                {
                    // A saved turn can begin with a message, such as that a nation wants to trade.
                    Press(message.GetVisualDescendants().OfType<Button>().First());
                    return true;
                }
                if (view.Modal is not { Inside: FormView form }) return true;
                turn = Turn(view.Memory);
                cities = Enumerable.Range(0, City.Count).Count(c => view.Memory.I16(City.At(c) + City.Owner) == v.Nation);
                end = string.Join(' ', form.All().OfType<TextBlock>().Select(t => t.Text));
                form.Part<Button>("btn_ok").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                return true;
            }, TimeSpan.FromMilliseconds(20));
            view.Watch(v, folder);
            Dispatcher.UIThread.RunJobs();
            string[] kept = [.. Directory.EnumerateFiles(folder, "turn *.sav", SearchOption.AllDirectories).Order(StringComparer.Ordinal)];
            // The game keeps its date from the last turn, in which the last city fell.
            Expect(end.Contains("the Mediterranean", StringComparison.Ordinal) == (v.Cities == City.Count) && (turn, cities) == (v.Turn, v.Cities) && kept.Length - v.Turn is 0 or 1 && !view.Watching,
                $"nation {v.Nation}, number {v.Seed}: turn {turn}, {cities} cities, {kept.Length} saved games, {clock.Elapsed.TotalSeconds:0} s. {end}");
            Expect(view.Game.Fixes == Fixes.All && !view.Game.ComputerBattlesOnMap, "the current rules are restored after the replay");
            if (kept.Length > 50)
            {
                view.LoadGame(kept[50]);
                Dispatcher.UIThread.RunJobs();
                Expect(Turn(view.Memory) == 50 && view.Game.AnyHuman, "one of them opens");
            }
            window.Close();
            Directory.Delete(folder, true);
        }
        return failures == 0 ? 0 : 1;
    }

    private static void Press(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    private static int Turn(GameMemory m) => (270 - m.I16(Addresses.Year)) * 24 + m.I16(Addresses.Season) * 6 + (m.I16(Addresses.Week) - 1) / 2;

    private static (MainView, Window) Open(OriginalFiles files, string folder, Settings settings, bool hurry)
    {
        var view = new MainView(files, settings, Path.Combine(folder, "settings.json")) { Hurry = hurry };
        var window = new Window { Width = 1100, Height = 760, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (view, window);
    }

    private static void ChooseBest(OriginalFiles files, Action<bool, string> expect)
    {
        string folder = Directory.CreateTempSubdirectory("openic2").FullName;
        (MainView view, Window window) = Open(files, folder, new Settings(Speed: 0), hurry: true);
        const int Illyria = 9, Greece = 7;
        bool submitted = false, started = false, allied = false;
        using var timer = DispatcherTimer.Run(() =>
        {
            if (view.Fault is { } fault && view.Modal is { } message)
            {
                expect(false, $"choosing a listed run failed with {fault.GetType().Name} ({fault.Message})");
                Dispatcher.UIThread.Post(() => Press(message.GetVisualDescendants().OfType<Button>().First()));
                return false;
            }
            if (!submitted && view.Modal is { Title: "Watch the strategist", Inside: Canvas choice })
            {
                submitted = true;
                Dispatcher.UIThread.Post(() =>
                {
                    var nation = choice.Children.OfType<ComboBox>().Single();
                    var list = choice.Children.OfType<ListBox>().Single();
                    var seed = choice.Children.OfType<TextBox>().Single();
                    var keep = choice.Children.OfType<CheckBox>().Single();
                    foreach (var (index, number, towns) in new (int, string, int)[]
                    {
                        (13, "109", 321), (15, "135", 325), (6, "114", 267), (8, "118", 264), (5, "128", 248), (Illyria, "157", 143),
                    })
                    {
                        nation.SelectedIndex = index;
                        expect(list.SelectedIndex == 0 && seed.Text == number
                            && list.SelectedItem is string result && result.Contains($"{towns} cities after 20 years", StringComparison.Ordinal),
                            $"nation {index} opens on its recorded {towns}-city finish");
                    }
                    nation.SelectedIndex = 3;
                    int alternate = list.Items.Cast<string>().ToList().FindIndex(line => line.Contains("116 · Expansion", StringComparison.Ordinal));
                    expect(alternate > 0, "another winning profile for the same seed is listed");
                    if (alternate >= 0) list.SelectedIndex = alternate;
                    expect(seed.Text == "116", "selecting another profile fills its seed");
                    seed.Text = "117";
                    expect(list.SelectedItem is "Custom game", "editing the seed switches to a custom game");
                    nation.SelectedIndex = Illyria;
                    expect(keep.IsChecked == false, "watching starts without keeping saves");
                    Press(choice.Children.OfType<Button>().Single(b => b.Content is "OK"));
                });
            }
            if (!view.Waits) return true;
            if (!started && Turn(view.Memory) == 0)
            {
                started = view.Memory.U8(Nation.At(Illyria) + Nation.Human) != 0
                    && view.Game.Fixes == Fixes.All && !view.Game.ComputerBattlesOnMap;
                if (started)
                {
                    Press(view.WatchBar.OneTurn);
                    return true;
                }
            }
            allied = Turn(view.Memory) == 1
                && view.Memory.I16(Nation.At(Illyria) + Nation.Relations + Greece * 2) == Relation.Alliance;
            view.StopWatching();
            return false;
        }, TimeSpan.FromMilliseconds(20));
        view.ChooseWatched();
        expect(started && allied, "the menu starts Illyria at turn zero, and its opening forms the alliance with Greece");
        window.Close();
        Directory.Delete(folder, true);
    }

    /// <summary>A few turns at a speed one can follow: wait, look around, one more turn, take over in a battle, and hand the nation back.</summary>
    private static void LookOn(OriginalFiles files, string? pictures, Action<bool, string> expect)
    {
        const int Seleucid = 2;
        string folder = Directory.CreateTempSubdirectory("openic2").FullName;
        (MainView view, Window window) = Open(files, folder, new Settings(Speed: 4, FastBattles: true), hurry: false);
        GameMemory m = view.Memory;
        int step = -1, held = 0, waited = 0;
        byte[] before = [];
        var clock = Stopwatch.StartNew();
        // Posted, because a press can open another window, and a timer does not tick again within its own tick.
        using var _ = DispatcherTimer.Run(() =>
        {
            Dispatcher.UIThread.Post(Step);
            return true;
        }, TimeSpan.FromMilliseconds(250));
        void Step()
        {
            // The limit includes the map animations before the first battle, even at 4x speed.
            if (clock.Elapsed > TimeSpan.FromMinutes(2)) view.StopWatching();
            Picture($"watch {step} {clock.Elapsed.TotalSeconds:00}");
            switch (step)
            {
                case -1 when view.Waits:
                    if (++waited < 4) break;
                    expect(Turn(m) == 0 && view.UnitMap.Width > 700 && view.UnitMap.Height > 500, $"it begins by waiting, with a large unit map of {view.UnitMap.Width} by {view.UnitMap.Height}");
                    expect(view.WatchLogPane.IsVisible && view.WatchLogPane.NewsLines.SequenceEqual(view.Game.NewsLines),
                        "the news pane is available before the strategist starts");
                    expect(view.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains("Turn 0/480", StringComparison.Ordinal) == true && t.Bounds.Width >= 170),
                        "the nation and turn fit in the main toolbar");
                    double logHeight = view.WatchLogPane.Bounds.Height;
                    ResizeLogs(-32);
                    expect(view.WatchLogPane.Bounds.Height >= logHeight + 30, "the bottom divider resizes both logs");
                    ResizeLogs(32);
                    waited = 0;
                    step++;
                    Press(view.WatchBar.Wait);
                    break;
                case 0 when view.Watching && Turn(m) >= 1 && m.I16(Addresses.CurrentNation) == Seleucid && view.Battlefield is null && view.Modal is null:
                    expect(view.WatchLogPane.IsVisible && view.WatchLogPane.BotLines.Count > 0 && view.WatchLogPane.NewsLines.SequenceEqual(view.Game.NewsLines),
                        "both logs are available and the news is current during play");
                    Press(view.WatchBar.Wait);
                    step++;
                    break;
                case 1:
                    if (++waited < 3) break;
                    before = m.Image.ToArray();
                    step++;
                    waited = 0;
                    view.Do("mn_Showarmies");
                    view.Do("sb_Endturn");
                    view.Do("sb_Newunit");
                    view.Do("sb_Balance");
                    break;
                case 2:
                    if (++waited < 3) break;
                    expect(view.Waits && Turn(m) >= 1 && m.U32(Addresses.RandomSeed) == BitConverter.ToUInt32(before, Addresses.RandomSeed - GameMemory.Start)
                        && m.At(Addresses.Armies, Addresses.ArmyBytes * Addresses.ArmyCapacity).SequenceEqual(before.AsSpan(Addresses.Armies - GameMemory.Start, Addresses.ArmyBytes * Addresses.ArmyCapacity)),
                        "while it waits, the player can look around but not give orders");
                    expect(view.Modal?.Title == "Balance sheet", "such as at the balance sheet");
                    Press(view.Modal!.GetVisualDescendants().OfType<Button>().First());
                    held = Turn(m);
                    Press(view.WatchBar.OneTurn);
                    step++;
                    break;
                case 3 when view.Waits:
                    expect(Turn(m) == held + 1, $"one more turn, from {held} to {Turn(m)}");
                    Press(view.WatchBar.FastBattles);
                    Press(view.WatchBar.Speeds[1].Button);
                    expect(!view.WatchBar.FastBattles.Classes.Contains("chosen") && view.WatchBar.Speeds.Count(s => s.Button.Classes.Contains("chosen")) == 1
                        && view.WatchBar.Speeds[1].Button.Classes.Contains("chosen"), "the speed can be changed on the bar");
                    Press(view.WatchBar.Speeds[2].Button);
                    Press(view.WatchBar.Wait);
                    step++;
                    break;
                case 4 when view.Battlefield is not null && m.U8(Addresses.BattleFlag) != 0 && view.Modal is null:
                    Press(view.WatchBar.TakeOver);
                    step++;
                    break;
            }
        }

        void ResizeLogs(int deltaY)
        {
            GridSplitter split = view.GetVisualDescendants().OfType<GridSplitter>().Single(s => s.ResizeDirection == GridResizeDirection.Rows);
            var from = split.TranslatePoint(new Point(split.Bounds.Width / 2, split.Bounds.Height / 2), window)!.Value;
            var to = from + new Vector(0, deltaY);
            window.MouseDown(from, MouseButton.Left, RawInputModifiers.None);
            window.MouseMove(to, RawInputModifiers.LeftMouseButton);
            window.MouseUp(to, MouseButton.Left, RawInputModifiers.None);
            window.UpdateLayout();
        }

        view.Watch(Seleucid, 105, new Manner(), null);
        expect(step == 5 && !view.Watching && view.Battlefield is not null && m.U8(Addresses.InBattle) != 0, "the player takes over in the middle of a battle");
        expect(!view.WatchLogPane.IsVisible && !view.WatchBar.IsVisible, "taking over closes the Watch logs and toolbar controls");
        // The player finishes it, and answers what follows.
        using var __ = DispatcherTimer.Run(() =>
        {
            if (!view.Watching && view.Modal is { Inside: FormView form }) Dispatcher.UIThread.Post(() => Press(form.Part<Button>(form.Has("btn_ok") ? "btn_ok" : "btn_no")));
            if (view.Waits) Press(view.WatchBar.Wait);
            if (view.Watching && Turn(m) >= held + 3) view.StopWatching();
            return true;
        }, TimeSpan.FromMilliseconds(50));
        for (int i = 0; i < 20 && view.Battlefield is { } map; i++) map.Tools.Do(() => Press(map.Tools.Part<Button>("sb_compgen")));
        for (int i = 0; i < 40 && view.Battlefield is not null; i++) Dispatcher.UIThread.RunJobs();
        expect(view.Battlefield is null && view.Game.AnyHuman, "and wins or loses it by hand");
        held = Turn(m);
        Press(view.WatchBar.FastBattles);
        clock.Restart();
        view.LetStrategistLead();
        expect(!view.Watching && Turn(m) >= held + 3 && view.Game.AnyHuman, $"the strategist goes on from there, {Turn(m) - held} turns in {clock.Elapsed.TotalSeconds:0} s");
        // The window in which the player chooses a game.
        using var ___ = DispatcherTimer.Run(() =>
        {
            if (view.Modal is not { Title: "Watch the strategist", Inside: Canvas choice }) return true;
            Dispatcher.UIThread.Post(() =>
            {
                Picture("watch choice");
                Press(choice.GetVisualDescendants().OfType<Button>().First(b => b.Content is "Cancel"));
            });
            return true;
        }, TimeSpan.FromMilliseconds(300));
        view.ChooseWatched();
        expect(!view.Watching && view.Modal is null, "the choice of games can be left");
        window.Close();
        Directory.Delete(folder, true);

        void Picture(string name)
        {
            if (pictures is null) return;
            Directory.CreateDirectory(pictures);
            using WriteableBitmap? frame = window.CaptureRenderedFrame();
            frame?.Save(Path.Combine(pictures, name + ".png"), new PngBitmapEncoderOptions());
        }
    }

    /// <summary>Also without pauses, a town that the strategist wins stays in view for a while, in its new colours.</summary>
    private static void Conquests(OriginalFiles files, string? pictures, Action<bool, string> expect)
    {
        string folder = Directory.CreateTempSubdirectory("openic2").FullName;
        (MainView view, Window window) = Open(files, folder, new Settings(Speed: 0, FastBattles: true), hurry: false);
        GameMemory m = view.Memory;
        var clock = Stopwatch.StartNew();
        var seen = new List<double>();
        bool right = true;
        double since = 0;
        using var _ = DispatcherTimer.Run(() =>
        {
            if (view.Waits) Press(view.WatchBar.Wait);
            if (view.UnitMap.Framed is not [var town, ..])
            {
                if (since > 0) seen.Add(clock.Elapsed.TotalSeconds - since);
                since = 0;
                if (seen.Count >= 3 || clock.Elapsed > TimeSpan.FromSeconds(60)) view.StopWatching();
                return true;
            }
            if (since > 0) return true;
            since = clock.Elapsed.TotalSeconds;
            int nation = Nation.At(m.I16(Addresses.CurrentNation)), x = town.X - m.I16(nation + Nation.MapX), y = town.Y - m.I16(nation + Nation.MapY);
            right &= x >= 0 && y >= 0 && x < view.UnitMap.Width / 32 - 1 && y < view.UnitMap.Height / 32 - 2 && view.WatchLogPane.BotLines.Any(line => line.StartsWith("Conquered: ", StringComparison.Ordinal))
                && Enumerable.Range(0, City.Count).Any(c => m.I16(City.At(c) + City.X) == town.X && m.I16(City.At(c) + City.Y) == town.Y && m.I16(City.At(c) + City.Owner) == 2);
            if (pictures is not null)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    Directory.CreateDirectory(pictures);
                    window.CaptureRenderedFrame()?.Save(Path.Combine(pictures, $"conquest {seen.Count}.png"), new PngBitmapEncoderOptions());
                });
            }
            return true;
        }, TimeSpan.FromMilliseconds(20));
        view.Watch(2, 105, new Manner(), null);
        expect(right && seen.Count >= 3 && seen.All(t => t > 1.3), $"conquered towns stay in view, for {string.Join(", ", seen.Select(t => $"{t:0.0}"))} s");
        window.Close();
        Directory.Delete(folder, true);
    }
}
