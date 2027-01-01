using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using OpenIC2.Engine;
using OpenIC2.Strategy;

namespace OpenIC2.App;

/// <summary>
/// The strategist leads the player's nation, and the player watches: it plays in this window, through the same rules, clicks and dialogs. All of it
/// happens within one order of the player, so that nothing else can come between; see docs/watching.md.
/// </summary>
public sealed partial class MainView : IStage
{
    private Autopilot? pilot;
    private WatchRecord? record;
    private bool waits, oneTurn, stop, listedRules;
    private readonly WatchBar watchBar = new() { IsVisible = false };
    private MenuItem? leadItem, watchItem;

    /// <summary>The strategist is leading the player's nation.</summary>
    public bool Watching { get; private set; }

    /// <summary>The strategist waits. The player can look around, but not give orders.</summary>
    public bool Waits => Watching && waits;

    /// <summary>The bar with the buttons for watching.</summary>
    public WatchBar WatchBar => watchBar;

    private bool Inspecting => Waits && battle is null && Modal is null;

    private bool IsHarmless(string name) => (name.Length > 3 && Array.IndexOf(nations, name[3..]) >= 0) || name.StartsWith("mn_Show", StringComparison.Ordinal) && name != "mn_Showhints" || name.StartsWith("sb_area", StringComparison.Ordinal)
        || name is "mn_News" or "sb_News" or "mn_Balancesheet" or "sb_Balance" or "mn_Findcity" or "sb_findcity"
            or "mn_Lightinfantry" or "mn_Heavyinfantry" or "mn_Archers" or "mn_Lightcavalry" or "mn_Heavycavalry" or "mn_Allmercs";

    private MenuItem MakeWatchMenu()
    {
        var watch = new MenuItem { Header = "Watch" };
        watchItem = new MenuItem { Header = "Watch the strategist play a new game..." };
        watchItem.Click += (_, _) => Look.Later(ChooseWatched);
        leadItem = new MenuItem { Header = "Let the strategist lead my nation from here" };
        leadItem.Click += (_, _) => Look.Later(LetStrategistLead);
        foreach (MenuItem item in (MenuItem[])[watchItem, leadItem])
        {
            dropDown.Add(item);
            watch.Items.Add(item);
        }
        watchBar.Wait.Click += (_, _) => Pause(!waits);
        watchBar.OneTurn.Click += (_, _) =>
        {
            oneTurn = true;
            Pause(false);
        };
        watchBar.TakeOver.Click += (_, _) => StopWatching();
        foreach (var (factor, button) in watchBar.Speeds) button.Click += (_, _) => SetSpeed(factor);
        watchBar.FastBattles.Click += (_, _) => SetFastBattles(!settings.FastBattles);
        return watch;
    }

    private void UpdateWatchMenu()
    {
        watchItem!.IsEnabled = !Watching;
        leadItem!.IsEnabled = !Watching && Playing && battle is null && m.U8(Record + Nation.Human) != 0;
        foreach (var (_, item) in computerItems) item.IsEnabled = !listedRules;
        foreach (var (_, item) in fixItems) item.IsEnabled = !listedRules;
    }

    /// <summary>Lets the strategist wait, or go on.</summary>
    public void Pause(bool wait)
    {
        waits = wait;
        watchBar.Wait.Content = wait ? "Go on" : "Wait";
    }

    /// <summary>The player leads the nation again, also in the middle of a battle.</summary>
    public void StopWatching()
    {
        stop = true;
        waits = false;
    }

    // ---- What to watch

    /// <summary>A line of the list of games.</summary>
    private static string Outcome(string nation, WatchedGame g)
    {
        string result = g.Cities == City.Count ? $"wins after {g.Turn} turns"
            : g.Turn >= 480 ? $"{g.Cities} cities after 20 years" : $"up to {g.Peak} cities, lost in turn {g.Turn}";
        string rules = g.Fixes switch { Fixes.All => "all fixes", Fixes.None => "fixes off", _ => "selected fixes" };
        if (g.ComputerBattlesOnMap) rules += ", computer battle maps";
        string strategy = g.ProfileName ?? (g.Strategy.Careful ? "Careful" : "Standard");
        return $"{nation}, {g.Seed} · {strategy} · {rules} · {result}";
    }

    /// <summary>Asks which game to watch.</summary>
    public void ChooseWatched() => Run(() =>
    {
        const int ListWidth = 540;
        string[] names = [.. nations.Take(Addresses.NationCount).Select(n => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(n.ToLowerInvariant()))];
        var nation = new ComboBox { ItemsSource = names, Width = 150, Height = 24 };
        var number = new TextBox { Width = 150, Height = 24, MaxLength = 10, Padding = new Thickness(3, 2), MinHeight = 0 };
        var keep = new CheckBox { Width = 16, Height = 18 };
        var known = new ListBox
        {
            Width = ListWidth, Height = 16 * 8 + 4, FontSize = Look.LetterSize,
        };
        WatchedGame[] campaigns = [];
        bool filling = false;
        known.SelectionChanged += (_, _) =>
        {
            if (known.SelectedIndex < 0 || known.SelectedIndex >= campaigns.Length) return;
            filling = true;
            number.Text = campaigns[known.SelectedIndex].Seed.ToString(CultureInfo.InvariantCulture);
            filling = false;
        };
        nation.SelectionChanged += (_, _) =>
        {
            if (nation.SelectedIndex < 0) return;
            known.SelectedIndex = -1;
            campaigns = WatchedGame.ForNation(nation.SelectedIndex);
            known.ItemsSource = campaigns.Select(g => Outcome(names[g.Nation], g)).Append("Custom game").ToArray();
            known.SelectedIndex = 0;
        };
        number.TextChanging += (_, _) =>
        {
            if (!filling && known.SelectedIndex >= 0) known.SelectedIndex = campaigns.Length;
        };
        nation.SelectedIndex = 0;
        bool start = false;
        var view = new Canvas { Width = ListWidth + 40, Height = 372, Background = Look.Face };
        void Add(Control c, double x, double y) => view.Children.Add(Look.At(c, x, y));
        void Text(string text, double x, double y, double width = ListWidth) => Add(new TextBlock { Text = text, Width = width, TextWrapping = TextWrapping.Wrap }, x, y);
        Text("Nation", 20, 20, 120);
        Add(nation, 150, 16);
        Text("The best recorded result for this nation is listed first.", 20, 53);
        Add(known, 20, 76);
        Text("Random number", 20, 228, 120);
        Add(number, 150, 224);
        Add(keep, 20, 258);
        Text("Keep every turn as a saved game (65 MB for a whole game)", 40, 258, 370);
        Text("Custom games use your current Rules and Fixes.", 20, 282);
        ShowModal(view, close =>
        {
            foreach (bool yes in (bool[])[true, false])
            {
                var button = new Button { Content = yes ? "OK" : "Cancel", Width = 80, Height = 25, IsDefault = yes, IsCancel = !yes };
                button.Click += (_, _) =>
                {
                    start = yes;
                    close();
                };
                Add(button, yes ? 190 : 310, 332);
            }
        }, "Watch the strategist");
        if (!start || nation.SelectedIndex < 0) return;
        if (Playing && !Ask("Are you sure you want to start a new game ?")) return;
        string? folder = keep.IsChecked == true ? WatchRecord.DefaultFolder : null;
        if (known.SelectedIndex >= 0 && known.SelectedIndex < campaigns.Length)
        {
            WatchListedGame(campaigns[known.SelectedIndex], folder);
            return;
        }
        if (!uint.TryParse(number.Text, NumberStyles.None, CultureInfo.InvariantCulture, out uint seed)) seed = NewSeed() % 1_000_000;
        WatchNewGame(nation.SelectedIndex, seed, WatchedGame.MannerFor(nation.SelectedIndex, seed), folder);
    });

    /// <summary>A new game with the strategist from its first turn on.</summary>
    /// <param name="folder">Where to keep a record, or null for none.</param>
    public void Watch(int nation, uint seed, Manner manner, string? folder) => Run(() => WatchNewGame(nation, seed, manner, folder));

    /// <summary>Replays the selected entry, including its rules from before the first computer turn.</summary>
    public void Watch(WatchedGame entry, string? folder) => Run(() => WatchListedGame(entry, folder));

    private void WatchListedGame(WatchedGame entry, string? folder)
    {
        (Fixes fixes, bool onMap) = (game.Fixes, game.ComputerBattlesOnMap);
        listedRules = true;
        try
        {
            ApplyFixes(entry.Fixes);
            ApplyComputerBattles(entry.ComputerBattlesOnMap);
            WatchNewGame(entry.Nation, entry.Seed, entry.Strategy, folder);
        }
        finally
        {
            listedRules = false;
            ApplyFixes(fixes);
            ApplyComputerBattles(onMap);
            UpdateWatchMenu();
        }
    }

    private void WatchNewGame(int nation, uint seed, Manner manner, string? folder)
    {
        if (Playing) CloseWindows();
        CloseBattle();
        GameFiles.LoadData(m, new MemoryStream(files.Data));
        m.SetU32(Addresses.RandomSeed, seed);
        game.InitialiseNewGame(ScreenHeight, DeskTop - ButtonsHeight);
        savedAs = null;
        m.SetU8(Nation.At(nation) + Nation.Human, 1);
        ShowBar();
        EnlargeUnitMap(nation);
        Watching = true;            // the first offers of peace and trade come before the strategist's first turn
        UpdateMenus();
        game.Play();
        if (battle is null && m.I16(Record + Nation.Capital) is >= 0 and var capital)
        {
            game.CentreOnCity(capital, (int)UnitMap.Width, (int)UnitMap.Height);
            UnitMap.Restore();
        }
        Lead(nation, manner, folder, $"{nations[nation].ToLowerInvariant()}-{seed}");
    }

    /// <summary>The strategist goes on with the present game.</summary>
    public void LetStrategistLead() => Run(() =>
    {
        if (!Playing || battle is not null || m.U8(Record + Nation.Human) == 0) return;
        int[] players = [.. Enumerable.Range(0, Addresses.NationCount).Where(n => m.U8(Nation.At(n) + Nation.Human) != 0)];
        if (players.Length > 1)
        {
            Tell("The strategist can only join a game with one player.");
            return;
        }
        Lead(players[0], WatchedGame.MannerFor(players[0], null), null, "");
    });

    private void ShowBar()
    {
        watchBar.Clear();
        watchBar.Say("Go on starts the strategist. The speed can be changed at any time.");
        watchBar.IsVisible = true;
        UpdateLayout();             // the windows above it have less room now
    }

    /// <summary>The unit map gets all the room beside the other two windows. The places are kept in the game, as if the player had moved them.</summary>
    private void EnlargeUnitMap(int nation)
    {
        int place = Nation.At(nation) + Nation.UnitMapPlace, area = Nation.At(nation) + Nation.AreaMapPlace;
        double left = m.I16(area) + AreaMapView.Fit(m.I16(area + 6), m.I16(area + 4)).Width + 2 * InnerWindow.Frame + 4;
        m.SetI16(place, (int)left);
        m.SetI16(place + 2, DeskTop);
        m.SetI16(place + 4, (int)Math.Max(300, desk.Bounds.Height - InnerWindow.TitleHeight - 2 * InnerWindow.Frame - 2));
        m.SetI16(place + 6, (int)Math.Max(300, desk.Bounds.Width - left - 2 * InnerWindow.Frame - 2));
    }

    // ---- The game

    /// <summary>Whether a line is for the player as well. Accounts and refused orders are only for the record.</summary>
    private static bool Tells(string line) => line.StartsWith("  ", StringComparison.Ordinal)
        && !((string[])["  offers", "  acts", "  first refusal"]).Any(s => line.StartsWith(s, StringComparison.Ordinal));

    private sealed class PlayerTakesOver : Exception;

    /// <summary>Plays turn after turn, until the game is over or the player takes the nation back.</summary>
    /// <remarks>Which nation has to be said: if an enemy attacks before the first turn, it is the enemy's turn, and the battle has begun.</remarks>
    private void Lead(int nation, Manner manner, string? folder, string name)
    {
        byte[] turn = m.Image.ToArray();
        (Watching, stop, oneTurn) = (true, false, false);
        ShowBar();
        Pause(true);                // the player looks around first, chooses the speed, and lets it begin
        try
        {
            pilot = new Autopilot(m, game, nation, selection, this, manner);
            record = folder is null ? null : new WatchRecord(folder, name, text => Tell(text));
            pilot.Reasons = new Lines(line =>
            {
                record?.Write(line);
                if (Tells(line)) watchBar.Say(line.Split(" | ")[0]);
            });
            UpdateMenus();
            Fight();
            while (!pilot.Seat.Over)
            {
                turn = m.Image.ToArray();
                watchBar.Title = $"The strategist leads {game.NationNameOf(pilot.Seat.Me)}.   Turn {pilot.Seat.Turn} of 480, {pilot.Seat.Holds(pilot.Seat.Me)} of {City.Count} cities";
                record?.Turn(pilot.Seat.Turn, WriteSave);
                if (oneTurn) Pause(true);
                oneTurn = false;
                BeforeOrder();
                owners = Owners();
                pilot.PlayTurn();
                if (!pilot.Seat.Over) pilot.Seat.EndTurn();
            }
            record?.Write(pilot.Seat.Holds(pilot.Seat.Me) == City.Count ? "All cities are conquered." : "The game is over.");
        }
        catch (PlayerTakesOver)
        {
            record?.Write("The player takes over.");
        }
        catch (Exception e) when (e is DivideByZeroException or ArgumentOutOfRangeException or IndexOutOfRangeException or InvalidDataException or InvalidOperationException or KeyNotFoundException)
        {
            End();
            Recover(turn, e);
        }
        finally
        {
            End();
        }
        if (!Playing) return;
        ShowTools();
        if (battle is null) UnitMap.Paint();
        else ShowBattle();

        void End()
        {
            (Watching, pilot, waits, owners) = (false, null, false, null);
            UnitMap.Framed = [];
            record?.Dispose();
            record = null;
            watchBar.IsVisible = false;
            UpdateMenus();
        }
    }

    /// <summary>Lets the window live between two orders, and is where the strategist waits or stops.</summary>
    public void BeforeOrder()
    {
        if (fighting) return;
        ShowConquest();
        if (waits) HoldStill();
        else if (Environment.TickCount64 - lastBreath > 30)
        {
            Live(TimeSpan.Zero);
            lastBreath = Environment.TickCount64;
        }
        if (stop) throw new PlayerTakesOver();
    }

    private long lastBreath;

    // ---- A town has changed hands
    /// <summary>How long a conquered town stays in view, at any speed.</summary>
    private static readonly TimeSpan ConquestTime = TimeSpan.FromSeconds(1.5);
    private short[]? owners;        // of all cities before the last order, during the strategist's own turn
    private (int X, int Y) lastChosen;

    /// <summary>How many times a conquest was shown.</summary>
    public int ConquestsShown { get; private set; }

    private short[] Owners() => [.. Enumerable.Range(0, City.Count).Select(c => m.I16(City.At(c) + City.Owner))];

    /// <summary>Before the next order the map stays with a town that the last one has won, so that one can see its new colours.</summary>
    private void ShowConquest()
    {
        if (owners is not { } before || Hurry) return;
        short[] now = Owners();
        int me = pilot!.Seat.Me;
        (int X, int Y) Place(int c) => (m.I16(City.At(c) + City.X), m.I16(City.At(c) + City.Y));
        // One conquest can bring several towns. The one beside the army comes first.
        int[] won = [.. Enumerable.Range(0, City.Count).Where(c => now[c] == me && before[c] != me)
            .OrderBy(c => Math.Max(Math.Abs(Place(c).X - lastChosen.X), Math.Abs(Place(c).Y - lastChosen.Y)))];
        owners = now;
        if (won.Length == 0 || !mapWindow.IsVisible) return;
        ConquestsShown++;
        watchBar.Say($"Conquered: {game.CityNameOf(won[0])}, from {game.NationNameOf(before[won[0]])}" + (won.Length switch
        {
            1 => "",
            <= 6 => ". It brings " + string.Join(", ", won.Skip(1).Select(game.CityNameOf)),
            _ => $". It brings {won.Length - 1} more towns",
        }));
        UnitMap.Framed = [.. won.Select(Place)];
        Follow(Place(won[0]).X, Place(won[0]).Y);
        for (var clock = System.Diagnostics.Stopwatch.StartNew(); clock.Elapsed < ConquestTime && !stop;) Live(TimeSpan.FromMilliseconds(30));
        HoldStill();
        UnitMap.Framed = [];
        UnitMap.Paint();
    }

    /// <summary>Moves the map if this square is not well in view.</summary>
    private void Follow(int x, int y)
    {
        int left = m.I16(Record + Nation.MapX), top = m.I16(Record + Nation.MapY), columns = (int)UnitMap.Width / 32, rows = (int)UnitMap.Height / 32 - 1;
        if (x < left + 2 || y < top + 2 || x >= left + columns - 2 || y >= top + rows - 2) game.CentreOn(x, y, (int)UnitMap.Width, (int)UnitMap.Height);
        UnitMap.Restore();
    }

    /// <summary>While the strategist has been told to wait, everything does, also in the middle of the enemy's turn in a battle.</summary>
    private void HoldStill()
    {
        while (Waits && !stop) Live(TimeSpan.FromMilliseconds(30));
        lastBreath = Environment.TickCount64;
    }

    private static void Live(TimeSpan time)
    {
        var frame = new DispatcherFrame();
        if (time > TimeSpan.Zero) DispatcherTimer.RunOnce(() => frame.Continue = false, time);
        else Dispatcher.UIThread.Post(() => frame.Continue = false, DispatcherPriority.Background);
        Dispatcher.UIThread.PushFrame(frame);
    }

    private bool Hidden => Hurry || settings.Speed <= 0;

    /// <summary>The map follows the unit that gets an order.</summary>
    public void Chosen(int x, int y)
    {
        lastChosen = (x, y);
        if (Hidden || !mapWindow.IsVisible) return;
        Follow(x, y);
        ShowSelected();
    }

    void IStage.EndTurn()
    {
        BeforeOrder();
        owners = null;
        CloseWindows();
        game.EndTurn();
        Fight();
    }

    public void WentBack()
    {
        CloseBattle();
        if (Playing && m.U8(Record + Nation.Human) != 0) TurnStarts();
    }

    public void Fight()
    {
        while (battle is not null)
        {
            pilot!.Lead(battle, () => battleOver, () =>
            {
                if (fighting) return;
                if (!Hidden)
                {
                    ShowBattle();
                    Wait(TimeSpan.FromMilliseconds(80));
                }
                BeforeOrder();
            });
            CloseBattle();
            Game.BattleOverDialog result = game.EndBattle();
            pilot.Fought();
            if (Hidden) result.Accept();
            else ShowResult(result);
            if (result.Next is Game.PeaceOfferDialog offer)
            {
                if (!Hidden) ShowOffer(offer);
                else if (pilot.Accepts(offer)) offer.Accept();
                else offer.Cancel();
            }
            UpdateMenus();
            if (!Playing) return;
            if (m.U8(Record + Nation.Human) == 0) game.Play();
            else
            {
                OpenWindows();
                ShowNews();
            }
        }
    }

    /// <summary>Presses a button of a dialog for the strategist, after some time to read it. The other buttons do nothing.</summary>
    private void PressLater(FormView view, string name)
    {
        foreach (Button b in view.All().OfType<Button>()) b.IsEnabled = false;
        TimeSpan time = TimeSpan.FromSeconds(2) / Math.Max(1, settings.Speed);
        DispatcherTimer.RunOnce(Press, time);
        void Press()
        {
            if (waits && !stop)
            {
                DispatcherTimer.RunOnce(Press, TimeSpan.FromMilliseconds(100));
                return;
            }
            var button = view.Part<Button>(name);
            button.IsEnabled = true;
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
    }

    private sealed class Lines(Action<string> to) : StringWriter(CultureInfo.InvariantCulture)
    {
        public override void WriteLine(string? value) => to(value ?? "");
    }
}

/// <summary>A start of a new game with the strategist, and how it is known to end by the rules of 1996.</summary>
/// <param name="Seed">The random number. The same one gives the same game.</param>
/// <param name="Turn">The turn of the victory or defeat, or 480 for the end of the 20 years.</param>
/// <param name="Cities">At the end.</param>
/// <param name="Peak">The most cities at the start of any turn.</param>
public sealed partial record WatchedGame(int Nation, uint Seed, WatchedGame.Style Way, int Turn, int Cities, int Peak)
{
    /// <summary>Ways of playing: Standard and Careful.</summary>
    public enum Style { Standard, Careful }

    public Manner? Profile { get; init; }
    public string? ProfileName { get; init; }
    public Fixes Fixes { get; init; } = Fixes.All;
    public bool ComputerBattlesOnMap { get; init; }

    public Manner Strategy => Profile ?? new(Careful: Way == Style.Careful);

    /// <summary>Earlier wins first, then deadline finishes by final cities, then lost games by peak cities and duration.</summary>
    public static WatchedGame[] ForNation(int nation) => [.. All.Where(game => game.Nation == nation).OrderBy(game => game.Rank)];

    private (int Ending, int Score, int Duration) Rank => (Cities, Turn) switch
    {
        (City.Count, _) => (0, Turn, 0),
        (_, >= 480) => (1, -Cities, 0),
        _ => (2, -Peak, -Turn),
    };

    /// <summary>For a custom start, use the historical style for a searched seed or the usual one for the nation.</summary>
    public static Manner MannerFor(int nation, uint? seed)
    {
        Style way = Search.FirstOrDefault(g => g.Nation == nation && g.Seed == seed)?.Way ?? Usual[nation];
        return new(Careful: way == Style.Careful);
    }
}

/// <summary>The bar below the windows while the strategist plays: what it does and why, and the player's buttons.</summary>
public sealed class WatchBar : DockPanel
{
    private const int Lines = 6;
    private readonly TextBlock title = new() { FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0) };
    private readonly TextBlock text = new() { Height = Lines * 16, FontSize = Look.SmallLetterSize, LineHeight = 16, Background = Brushes.White, Padding = new Thickness(4, 0), TextWrapping = TextWrapping.NoWrap };
    private readonly Queue<string> last = new();

    public WatchBar()
    {
        Background = Look.Face;
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(4), Children = { Wait, OneTurn, TakeOver } };
        buttons.Children.Add(new TextBlock { Text = "Speed", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) });
        buttons.Children.AddRange(Speeds.Select(s => s.Button));
        buttons.Children.AddRange([FastBattles, title]);
        SetDock(buttons, Dock.Top);
        Children.AddRange([buttons, text]);
    }

    public Button Wait { get; } = new() { Content = "Wait", Width = 80, Height = 24, Focusable = false };
    public Button OneTurn { get; } = new() { Content = "One turn", Width = 80, Height = 24, Focusable = false };
    public Button TakeOver { get; } = new() { Content = "I take over", Width = 100, Height = 24, Focusable = false };

    /// <summary>The speeds of the menu, 0 for no pauses.</summary>
    public IReadOnlyList<(int Factor, Button Button)> Speeds { get; } =
        [.. new[] { (1, "1996"), (2, "2 x"), (4, "4 x"), (0, "No pauses") }.Select(s => (s.Item1, new Button { Content = s.Item2, Width = s.Item1 == 0 ? 76 : 44, Height = 24, Focusable = false }))];

    public Button FastBattles { get; } = new() { Content = "Fast battles", Width = 90, Height = 24, Focusable = false };

    /// <summary>Shows which speed is chosen.</summary>
    public void ShowSpeed(int speed, bool fastBattles)
    {
        foreach (var (factor, button) in Speeds) button.Classes.Set("chosen", factor == speed);
        FastBattles.Classes.Set("chosen", fastBattles);
    }

    public string Title { get => title.Text ?? ""; set => title.Text = value; }
    public string Text => text.Text ?? "";

    public void Clear()
    {
        last.Clear();
        text.Text = "";
    }

    public void Say(string line)
    {
        last.Enqueue(line.Trim());
        while (last.Count > Lines) last.Dequeue();
        text.Text = string.Join('\n', last);
    }
}

/// <summary>A watched game on disk: every turn as a saved game, and the strategist's reasons. A full disk ends the record, not the game.</summary>
public sealed class WatchRecord : IDisposable
{
    private readonly string folder;
    private readonly Action<string> tell;
    private StreamWriter? reasons;

    public static string DefaultFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments, Environment.SpecialFolderOption.Create), "OpenIC2", "Watched games");

    public WatchRecord(string where, string name, Action<string> tell)
    {
        this.tell = tell;
        folder = Path.Combine(where, $"{name} {DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss", CultureInfo.InvariantCulture)}");
        Try(() =>
        {
            Directory.CreateDirectory(folder);
            reasons = new StreamWriter(Path.Combine(folder, "reasons.txt"), false, new UTF8Encoding(false)) { AutoFlush = true };
        });
    }

    public void Turn(int turn, Action<string> save)
    {
        if (reasons is not null) Try(() => save(Path.Combine(folder, $"turn {turn:000}.sav")));
    }

    public void Write(string line)
    {
        if (reasons is not null) Try(() => reasons.WriteLine(line));
    }

    private void Try(Action write)
    {
        try
        {
            write();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            reasons = null;
            tell($"The game goes on without a record. {e.Message}");
        }
    }

    public void Dispose() => reasons?.Dispose();
}
