using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenIC2.Engine;
using OpenIC2.Original;

namespace OpenIC2.App;

/// <summary>
/// The main window's inside: menu, buttons, and the desk on which the game's windows lie. It also answers the rules' requests.
/// The rules run on the window's own thread. While they wait for an answer or a pause, the window goes on in a nested loop.
/// </summary>
public sealed partial class MainView : UserControl, IGameEvents
{
    /// <summary>Saved games keep places on the whole screen. This is the height of the title, menu and buttons above the desk.</summary>
    private const int DeskTop = 70, ButtonsHeight = 29;
    private static readonly string[] AlwaysOn = ["mn_Newgame", "mn_Open", "mn_Exit", "mt_Help"];
    private readonly OriginalFiles files;
    private Settings settings;
    private readonly string settingsFile;
    private readonly GameMemory m = new();
    private readonly Game game;
    private readonly AreaMap marks;
    private readonly MapSelection selection = new();
    private readonly Dictionary<string, MenuItem> menu = [];
    private readonly Dictionary<(Key, KeyModifiers), string> keys = [];
    private readonly Canvas desk = new() { Background = Look.Shadow, ClipToBounds = true };
    private readonly Panel modals = new();
    private readonly LayoutTransformControl zoom = new();
    private readonly FormView tools;
    private readonly InnerWindow areaWindow, mapWindow, infoWindow;
    private readonly string[] nations;
    private string? savedAs;
    private bool hints = true;

    /// <summary>The main window's title has changed.</summary>
    public event Action<string>? TitleChanged;
    public event Action? QuitWanted;

    /// <param name="debug">Shows the menu Fixes.</param>
    public MainView(OriginalFiles files, Settings settings, string settingsFile, bool debug = false)
    {
        (this.files, this.settings, this.settingsFile) = (files, settings, settingsFile);
        game = new Game(m, this);
        marks = new AreaMap(game);
        FontFamily = Look.Letters;
        FontSize = Look.LetterSize;
        Foreground = Brushes.Black;
        Focusable = true;

        FormObject main = files.Resources.Form("TPremierForm");
        tools = new FormView(new FormObject("", "buttons", new Dictionary<string, object?>(), main.Part("Panel1").Parts)) { Height = ButtonsHeight, HorizontalAlignment = HorizontalAlignment.Left };
        nations = [.. main.Part("mt_Nations").Parts.Select(n => n.Name["mn_".Length..])];
        foreach (FormObject button in main.Part("Panel1").Parts) tools.On(button.Name, () => Do(button.Name));

        Information = new InformationView();
        UnitMap = new UnitMapView(files.Resources.Form("TUnitMap")) { Game = game, Memory = m, Selection = selection };
        Area = new AreaMapView(files.Resources.Form("TAreaMap")) { Memory = m, Marks = marks, UnitMap = UnitMap };
        UnitMap.Clicked += (x, y, right) => Run(() => ClickOnMap(x, y, right), harmless: true);
        Area.Clicked += (x, y) => Run(() =>
        {
            game.CentreMap(x, y, (int)Area.Width, (int)Area.Height, (int)UnitMap.Width, (int)UnitMap.Height);
            UnitMap.Restore();
        }, harmless: true);
        UnitMap.Painted += Area.PaintFrame;
        foreach (FormObject button in files.Resources.Form("TAreaMap").Part("Panel1").Parts) Area.Tools.On(button.Name, () => Do(button.Name));
        foreach (FormObject button in files.Resources.Form("TUnitMap").Part("Panel1").Parts) UnitMap.Tools.On(button.Name, () => Do(button.Name));
        UnitMap.ShowTools(false, false, false);

        areaWindow = new InnerWindow("Area map", Area, canResize: true) { IsVisible = false };
        mapWindow = new InnerWindow("Unit map", UnitMap, canResize: true) { IsVisible = false };
        infoWindow = new InnerWindow("Information", Information, canResize: true) { IsVisible = false };
        areaWindow.Resized += () =>
        {
            (Area.Width, Area.Height) = AreaMapView.Fit(Area.Width, Area.Height);
            marks.Clear();
            Area.Paint();
        };
        mapWindow.Resized += () =>
        {
            (UnitMap.Width, UnitMap.Height) = UnitMapView.Fit(UnitMap.Width, UnitMap.Height);
            UnitMap.Paint();
        };
        mapWindow.Resizing += UnitMap.Paint;
        infoWindow.Resizing += () => Information.Show(Information.Lines, Information.ShowsNews);
        infoWindow.Resized += () => Information.Show(Information.Lines, Information.ShowsNews);
        desk.Children.AddRange([mapWindow, areaWindow, infoWindow]);

        Menu bar = MakeMenu(main, debug);
        var toolbar = new DockPanel { Background = Look.Face, Height = ButtonsHeight, ClipToBounds = true };
        DockPanel.SetDock(watchBar, Dock.Left);
        DockPanel.SetDock(tools, Dock.Left);
        toolbar.Children.AddRange([watchBar, tools, watchBar.Status]);
        var workspace = new Grid { RowDefinitions = { watchDeskRow, new RowDefinition(GridLength.Auto), watchLogRow } };
        watchLogDivider.IsVisible = false;
        Grid.SetRow(watchLogDivider, 1);
        Grid.SetRow(watchLogs, 2);
        workspace.Children.AddRange([desk, watchLogDivider, watchLogs]);
        DockPanel.SetDock(bar, Dock.Top);
        DockPanel.SetDock(toolbar, Dock.Top);
        zoom.Child = new Panel { Children = { new DockPanel { Children = { bar, toolbar, workspace } }, modals, helpLayer } };
        Content = zoom;
        SetScale(settings.Scale);
        SetFixes(settings.Fixes);
        SetSpeed(settings.Speed);
        SetFastBattles(settings.FastBattles);
        SetComputerBattles(settings.ComputerBattlesOnMap);
        GameFiles.LoadData(m, new MemoryStream(files.Data));
        m.SetU32(Addresses.RandomSeed, NewSeed());
        game.InitialiseNewGame(ScreenHeight, DeskTop - ButtonsHeight);
        UpdateMenus();
    }

    public UnitMapView UnitMap { get; }
    public AreaMapView Area { get; }
    public InformationView Information { get; }
    public GameMemory Memory => m;
    public Game Game => game;
    /// <summary>The window that has to be answered before anything else, if any.</summary>
    public InnerWindow? Modal => modals.Children.LastOrDefault() is Canvas { Children: [InnerWindow w] } ? w : null;

    /// <summary>For tests: the start of the random numbers of the next new game.</summary>
    public uint? Seed { get; set; }

    /// <summary>For tests: leaves out all pauses and sounds.</summary>
    public bool Hurry { get; init; }

    private uint NewSeed() => Seed ?? (uint)Random.Shared.NextInt64(uint.MaxValue);
    private short ScreenHeight => (short)Math.Clamp(Bounds.Height / settingsScale + DeskTop, 600, 2000);
    private int settingsScale = 1;
    private bool Playing => game.AnyHuman;

    // ---- Menu, buttons and keys

    private readonly List<MenuItem> dropDown = [];

    private Menu MakeMenu(FormObject main, bool debug)
    {
        var bar = new Menu { Background = Look.Face };
        foreach (FormObject o in main.Part("MainMenu").Parts) bar.Items.Add(Item(o));
        var size = new MenuItem { Header = "Size" };
        for (int scale = 1; scale <= 4; scale++)
        {
            int s = scale;
            var item = new MenuItem { Header = $"{s * 100} %" };
            dropDown.Add(item);
            item.Click += (_, _) => SetScale(s);
            size.Items.Add(item);
        }
        bar.Items.Insert(bar.Items.Count - 1, size);         // these five are not in the original
        var speed = new MenuItem { Header = "Speed" };
        foreach (var (factor, text) in (ReadOnlySpan<(int, string)>)[(OriginalSpeed, "As in 1996"), (2, "Twice as fast"), (4, "Four times as fast"), (NoPauses, "Without pauses")])
        {
            int f = factor;
            var item = new MenuItem { Header = text };
            item.Click += (_, _) => SetSpeed(f);
            speedItems.Add((f, item));
            dropDown.Add(item);
            speed.Items.Add(item);
        }
        fastItem = new MenuItem { Header = "Fast battles: the computer leads both sides" };
        fastItem.Click += (_, _) => SetFastBattles(!settings.FastBattles);
        dropDown.Add(fastItem);
        speed.Items.Add(new Separator());
        speed.Items.Add(fastItem);
        var opponentActivity = new MenuItem { Header = "Show opponent activity", Icon = settings.ShowOpponentActivity ? new TextBlock { Text = "✓" } : null };
        opponentActivity.Click += (_, _) =>
        {
            settings = settings with { Folder = files.Folder, ShowOpponentActivity = !settings.ShowOpponentActivity };
            settings.Save(settingsFile);
            opponentActivity.Icon = settings.ShowOpponentActivity ? new TextBlock { Text = "✓" } : null;
        };
        dropDown.Add(opponentActivity);
        speed.Items.Add(opponentActivity);
        bar.Items.Insert(bar.Items.Count - 1, speed);
        var rules = new MenuItem { Header = "Rules" };
        foreach (var (onMap, text) in (ReadOnlySpan<(bool, string)>)[(false, "Computer nations settle battles by strength, as in 1996"), (true, "Computer nations fight on the battle map, unseen")])
        {
            bool map = onMap;
            var item = new MenuItem { Header = text };
            item.Click += (_, _) => SetComputerBattles(map);
            computerItems.Add((map, item));
            dropDown.Add(item);
            rules.Items.Add(item);
        }
        bar.Items.Insert(bar.Items.Count - 1, rules);
        var fixes = new MenuItem { Header = "Fixes" };
        foreach (var (fix, text) in FixTexts)
        {
            var item = new MenuItem { Header = text };
            item.Click += (_, _) => SetFixes(fix is Fixes.All or Fixes.None ? fix : settings.Fixes ^ fix);
            fixItems.Add((fix, item));
            dropDown.Add(item);
            if (fix == Fixes.All) fixes.Items.Add(new Separator());
            fixes.Items.Add(item);
        }
        if (debug) bar.Items.Insert(bar.Items.Count - 1, fixes);
        bar.Items.Insert(bar.Items.Count - 1, MakeWatchMenu());
        var scenarios = new MenuItem { Header = "Two seats" };
        foreach (PairScenario scenario in PairScenario.All)
        {
            var item = new MenuItem { Header = scenario.Title };
            dropDown.Add(item);
            item.Click += (_, _) => Look.Later(() => Run(() => NewGame(scenario)));
            scenarios.Items.Add(item);
        }
        var jointStarts = new MenuItem { Header = "Joint alliance" };
        foreach (var (id, seed) in (ReadOnlySpan<(string, uint)>)
            [("galatia-bithynia", 171), ("illyria-greece", 157), ("dacia-thracia", 165), ("dacia-thracia", 171)])
        {
            PairScenario scenario = PairScenario.All.Single(pair => pair.Id == id);
            uint openingSeed = seed;
            var item = new MenuItem { Header = $"{scenario.Title} · Seed {openingSeed}" };
            dropDown.Add(item);
            item.Click += (_, _) => Look.Later(() => Run(() => NewGame(scenario, openingSeed, jointAlliance: true)));
            jointStarts.Items.Add(item);
        }
        scenarios.Items.Add(new Separator());
        scenarios.Items.Add(jointStarts);
        var jointAlliance = new MenuItem { Header = "Keep alliance and share war declarations" };
        jointAlliance.Icon = settings.JointAlliance ? new TextBlock { Text = "✓" } : null;
        jointAlliance.Click += (_, _) =>
        {
            settings = settings with { Folder = files.Folder, JointAlliance = !settings.JointAlliance };
            settings.Save(settingsFile);
            jointAlliance.Icon = settings.JointAlliance ? new TextBlock { Text = "✓" } : null;
        };
        dropDown.Add(jointAlliance);
        scenarios.Items.Add(jointAlliance);
        bar.Items.Insert(bar.Items.Count - 1, scenarios);
        return bar;

        object Item(FormObject o)
        {
            if (o.Text("Caption") == "-") return new Separator();
            var item = new MenuItem { Header = o.Text("Caption") };
            menu[o.Name] = item;
            if (!o.Name.StartsWith("mt_", StringComparison.Ordinal)) dropDown.Add(item);
            if (o.Number("ShortCut") is > 0 and var code && (code & 0x2000) != 0)
            {
                char letter = (char)(code & 0xFF);
                keys[(char.IsDigit(letter) ? Key.D0 + letter - '0' : Key.A + letter - 'A', KeyModifiers.Shift)] = o.Name;
                item.InputGesture = new KeyGesture(char.IsDigit(letter) ? Key.D0 + letter - '0' : Key.A + letter - 'A', KeyModifiers.Shift);
            }
            foreach (FormObject part in o.Parts) item.Items.Add(Item(part));
            if (o.Parts.Count == 0) item.Click += (_, _) => Look.Later(() => Do(o.Name));
            return item;
        }
    }

    private static readonly (Fixes Fix, string Text)[] FixTexts =
    [
        (Fixes.Settlement, "Players who settle after a battle end their war"), (Fixes.Resentment, "Resentment fades between all nations"),
        (Fixes.Recruits, "New recruits can be mobilised at once without mix-ups"), (Fixes.FleetWarning, "End turn always warns of damaged fleets"),
        (Fixes.Shots, "Computer: no shooting without shots"), (Fixes.Spending, "Computer: no mercenaries or repairs it cannot pay"),
        (Fixes.Placement, "Computer: one unit on a square"), (Fixes.Hunger, "Armies short of supplies are recognised"),
        (Fixes.Leftovers, "Computer: no decisions by leftover memory"),
        (Fixes.Revival, "Only fallen nations rise again"), (Fixes.Weakness, "Armies without strength do not stop the game"), (Fixes.Cargo, "Armies lost at sea leave their own fleet"), (Fixes.Spelling, "Spelling"),
        (Fixes.ConquestNews, "Announce every conquest in the news"), (Fixes.All, "All fixes"), (Fixes.None, "None, as in 1996"),
    ];
    private readonly List<(Fixes Fix, MenuItem Item)> fixItems = [];

    private const int NoPauses = 0;
    private const int OriginalSpeed = 1;
    private readonly List<(int Factor, MenuItem Item)> speedItems = [];

    /// <summary>Divides the time that steps, sounds and the pauses in battles take. 0 leaves it out, and units arrive at once.</summary>
    public void SetSpeed(int factor)
    {
        if (!speedItems.Any(s => s.Factor == factor)) factor = OriginalSpeed;
        foreach (var (f, item) in speedItems) item.Icon = f == factor ? new TextBlock { Text = "•" } : null;
        watchBar.ShowSpeed(factor, settings.FastBattles);
        if (factor == settings.Speed) return;
        settings = settings with { Folder = files.Folder, Speed = factor };
        settings.Save(settingsFile);
    }

    private MenuItem? fastItem;

    /// <summary>From the next battle on, the computer leads both sides without any pause, and the player sees the result.</summary>
    public void SetFastBattles(bool fast)
    {
        fastItem!.Icon = fast ? new TextBlock { Text = "✓" } : null;
        watchBar.ShowSpeed(settings.Speed, fast);
        if (fast == settings.FastBattles) return;
        settings = settings with { Folder = files.Folder, FastBattles = fast };
        settings.Save(settingsFile);
    }

    private readonly List<(bool OnMap, MenuItem Item)> computerItems = [];

    /// <summary>How computer nations settle battles among themselves from now on, see <see cref="Game.ComputerBattlesOnMap"/>.</summary>
    public void SetComputerBattles(bool onMap)
    {
        ApplyComputerBattles(onMap);
        if (onMap == settings.ComputerBattlesOnMap) return;
        settings = settings with { Folder = files.Folder, ComputerBattlesOnMap = onMap };
        settings.Save(settingsFile);
    }

    /// <summary>Corrects faults of the original from now on, see docs/m7.md.</summary>
    public void SetFixes(Fixes fixes)
    {
        ApplyFixes(fixes);
        if (fixes == settings.Fixes) return;
        settings = settings with { Folder = files.Folder, Fixes = fixes };
        settings.Save(settingsFile);
    }

    private void ApplyComputerBattles(bool onMap)
    {
        game.ComputerBattlesOnMap = onMap;
        foreach (var (map, item) in computerItems) item.Icon = map == onMap ? new TextBlock { Text = "•" } : null;
    }

    private void ApplyFixes(Fixes fixes)
    {
        game.Fixes = fixes;
        foreach (var (fix, item) in fixItems)
            item.Icon = (fix == Fixes.None ? fixes == fix : (fixes & fix) == fix) ? new TextBlock { Text = "✓" } : null;
    }

    private void SetScale(int scale)
    {
        settingsScale = Math.Clamp(scale, 1, 4);
        zoom.LayoutTransform = new ScaleTransform(settingsScale, settingsScale);
        // Menus that drop down are windows of their own, which the transformation does not reach.
        foreach (MenuItem item in dropDown) item.FontSize = Look.LetterSize * settingsScale;
        if (settingsScale == settings.Scale) return;
        settings = settings with { Folder = files.Folder, Scale = settingsScale };
        settings.Save(settingsFile);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && e.Key == Key.F1)
        {
            ShowHelp(HelpNumber());
            e.Handled = true;
        }
        if (e.Handled || Modal is not null || !Playing || battle is not null || UnitMap.OpponentView is not null) return;
        string? command = keys.GetValueOrDefault((e.Key, e.KeyModifiers));
        if (e.KeyModifiers == KeyModifiers.Control)         // original 0x45B950
            command = e.Key switch { Key.A => "mn_Showarmies", Key.C => "mn_Showcities", Key.F => "mn_Showfleets", Key.L => "mn_Showall", Key.Q => "mn_Showcapital", _ => null };
        if (e.Key == Key.N && e.KeyModifiers is KeyModifiers.Shift or KeyModifiers.Control)
        {
            int nation = e.KeyModifiers == KeyModifiers.Control ? Current : m.I16(Record + Nation.ShownNation);
            if (nation < Addresses.NationCount) ShowNation(nation);
        }
        else if (command is not null) Look.Later(() => Do(command));
        else return;
        e.Handled = true;
    }

    private int Current => m.I16(Addresses.CurrentNation);
    private int Record => Nation.At(Current);

    /// <summary>Carries out what a menu entry or button of the original does, by its name there.</summary>
    public void Do(string name)
    {
        if (Watching && name == "mn_Exit") QuitWanted?.Invoke();
        else if (Watching && name == "mn_Helptopics") ShowHelp();
        else Run(() => Carry(name), harmless: IsHarmless(name));
    }

    private void Carry(string name)
    {
        if (name.Length > 3 && Array.IndexOf(nations, name[3..]) is >= 0 and var nation)
        {
            SelectNation(nation);
            return;
        }
        switch (name)
        {
            case "mn_Newgame": NewGame(); break;
            case "mn_Open" or "sb_Open": Open(); break;
            case "mn_Save" or "sb_Save": Save(savedAs); break;
            case "mn_SaveAs": Save(null); break;
            case "mn_Exit": QuitWanted?.Invoke(); break;
            case "mn_Endturn" or "sb_Endturn": EndTurn(); break;
            case "mn_News" or "sb_News": ShowNews(); break;
            case "mn_Showcities" or "sb_areacits": Area.Add(marks.Show(0)); break;
            case "mn_Showcapital" or "sb_areacap": Area.Add(marks.Show(1)); break;
            case "mn_Showarmies" or "sb_areaarms": Area.Add(marks.Show(2)); break;
            case "mn_Showfleets" or "sb_areaflts": Area.Add(marks.Show(3)); break;
            case "mn_Showall" or "sb_areaalln": Area.Add(marks.ShowAll()); break;
            case "mn_Lightinfantry" or "sb_areali": Area.Add(marks.Show(4)); break;
            case "mn_Heavyinfantry" or "sb_areahi": Area.Add(marks.Show(5)); break;
            case "mn_Archers" or "sb_areaarch": Area.Add(marks.Show(6)); break;
            case "mn_Lightcavalry" or "sb_arealc": Area.Add(marks.Show(7)); break;
            case "mn_Heavycavalry" or "sb_areahc": Area.Add(marks.Show(8)); break;
            case "mn_Allmercs" or "sb_areaallm": Area.Add(marks.Show(9)); break;
            case "sb_areatog":
                game.ToggleAreaMap();
                marks.Clear();
                Area.Paint();
                break;
            case "mn_Helptopics": ShowHelp(); break;
            case "mn_Cancelselection" or "sb_cancel": ClearSelection(); break;
            case "mn_Showhints":
                hints = !hints;
                m.SetU8(Record + Nation.Hints, (byte)(hints ? 1 : 0));
                ShowHints();
                break;
            default:
                if (!DoOrder(name)) Tell("This part of the game is not in OpenIC2 yet.");
                break;
        }
    }

    private int running;

    /// <summary>One order at a time: while the rules are at work, or a window waits for an answer, other clicks do nothing.</summary>
    /// <param name="harmless">It changes nothing in the game, so the player can do it while the strategist has been told to wait.</param>
    private void Run(Action order, bool harmless = false)
    {
        if (running > 0 && !(harmless && Inspecting && UnitMap.OpponentView is null)) return;
        running++;
        byte[] before = m.Image.ToArray();
        PairScenario? previousAlliance = m.JointAlliance;
        try
        {
            order();
            while (fighting || battleOver)
            {
                if (fighting) FightFast();
                if (battleOver) ConcludeBattle();
            }
        }
        catch (Exception e) when (e is DivideByZeroException or ArgumentOutOfRangeException or IndexOutOfRangeException or InvalidDataException)
        {
            m.JointAlliance = previousAlliance;
            Recover(before, e);
        }
        finally
        {
            running--;
        }
    }

    /// <summary>What stopped the last order that could not be finished.</summary>
    public Exception? Fault { get; private set; }

    /// <summary>
    /// The original has faults that stop it, such as an army without any strength, see docs/m5.md. Here the game goes back to the time before
    /// the order. The random numbers start anew, or the same would happen again.
    /// </summary>
    private void Recover(byte[] before, Exception fault)
    {
        Fault = fault;
        before.CopyTo(m.Image);
        EndOpponentView();
        m.SetU32(Addresses.RandomSeed, NewSeed() + 1);
        CloseBattle();
        UpdateMenus();
        if (m.U8(Addresses.InBattle) != 0) ResumeBattle();
        else if (Playing && m.U8(Record + Nation.Human) != 0) TurnStarts();
        Tell("The game has run into a fault that also stops the original. Everything is as it was before your last order. If you try again, chance will decide differently.");
    }

    private void UpdateMenus()
    {
        UpdateWatchMenu();
        foreach (var (name, item) in menu) item.IsEnabled = Watching ? IsHarmless(name) || name is "mn_Exit" or "mn_Helptopics" || name.StartsWith("mt_", StringComparison.Ordinal) : (Playing && battle is null) || (battle is not null && name is "mn_Save" or "mn_SaveAs") || AlwaysOn.Contains(name) || name.StartsWith("mt_", StringComparison.Ordinal) || name is "mn_Helptopics" or "mn_About" or "mn_Showhints";
        double width = 0;
        foreach (FormObject button in tools.Form.Parts)
        {
            Button control = tools.Part<Button>(button.Name);
            control.IsVisible = Watching ? battle is null && IsHarmless(button.Name) : (Playing && battle is null) || button.Name == "sb_Open" || (battle is not null && button.Name == "sb_Save");
            if (control.IsVisible) width = Math.Max(width, Canvas.GetLeft(control) + control.Width);
        }
        tools.Width = width;
        for (int n = 0; n < Addresses.NationCount && Playing; n++) SetNation(n, m.I16(Nation.At(n) + Nation.Unity) != 0);
    }

    private void SetNation(int nation, bool alive) =>
        menu["mn_" + nations[nation]].IsEnabled = tools.Part<Button>("sb_" + nations[nation]).IsEnabled = alive;

    private void ShowHints()
    {
        menu["mn_Showhints"].Icon = hints ? new TextBlock { Text = "✓" } : null;
        foreach (FormView view in (FormView[])[tools, UnitMap.Tools, Area.Tools])
            foreach (FormObject part in view.Form.Parts) ToolTip.SetServiceEnabled(view.Part<Control>(part.Name), hints);
    }

    // ---- The three windows

    /// <summary>Puts the windows where the nation's player had them, original 0x45BA8C.</summary>
    private void OpenWindows()
    {
        if (battle is not null) return;
        Place(areaWindow, Nation.AreaMapPlace, AreaMapView.Fit);
        Place(mapWindow, Nation.UnitMapPlace, UnitMapView.Fit);
        Place(infoWindow, Nation.InformationPlace, (w, h) => ((int)w, (int)h / InformationView.LineHeight * InformationView.LineHeight));
        hints = m.U8(Record + Nation.Hints) != 0;
        ShowHints();
        marks.Clear();
        UnitMap.Restore();
        Area.Paint();
        void Place(InnerWindow w, int field, Func<double, double, (int, int)> fit)
        {
            double Word(int i) => m.I16(Record + field + i * 2);
            w.Place = new Point(Math.Clamp(Word(0), 0, Math.Max(0, desk.Bounds.Width - 60)), Math.Clamp(Word(1) - DeskTop, 0, Math.Max(0, desk.Bounds.Height - 60)));
            double room = desk.Bounds.Height - w.Place.Y - InnerWindow.TitleHeight - 2 * InnerWindow.Frame;
            (double height, double width) = (Math.Clamp(Word(2), 60, Math.Max(60, room)), Math.Clamp(Word(3), 60, 4000));
            (w.Inside.Width, w.Inside.Height) = fit(width, height);
            w.IsVisible = true;
        }
    }

    /// <summary>Original 0x45BB1C.</summary>
    private void StorePlaces()
    {
        if (battle is not null || UnitMap.OpponentView is not null) return;
        Store(areaWindow, Nation.AreaMapPlace);
        Store(mapWindow, Nation.UnitMapPlace);
        Store(infoWindow, Nation.InformationPlace);
        void Store(InnerWindow w, int field)
        {
            if (!w.IsVisible) return;
            double[] words = [w.Place.X, w.Place.Y + DeskTop, w.Inside.Height, w.Inside.Width];
            for (int i = 0; i < 4; i++) m.SetI16(Record + field + i * 2, (int)words[i]);
        }
    }

    private void CloseWindows()
    {
        StorePlaces();
        areaWindow.IsVisible = mapWindow.IsVisible = infoWindow.IsVisible = false;
        ClearTurnSelection();
    }

    private void ClearTurnSelection()
    {
        UnitMap.ShowTools(false, false, false);
        marks.Clear();
        (selection.X, selection.Y, selection.City, selection.Army, selection.Fleet) = (-1, -1, -1, -1, -1);
    }

    private void ShowNews()
    {
        if (Watching) NewsChanged();
        else Information.Show(game.NewsLines, news: true);
    }

    private void ShowLines() => Information.Show(game.InformationLines, news: false);

    private void ShowNation(int nation)
    {
        game.ShowNation(nation);
        ShowLines();
    }

    /// <summary>Original 0x45B660. The last button stands for all nations.</summary>
    private void SelectNation(int nation)
    {
        game.SelectNation(nation);
        for (int n = 0; n < nations.Length; n++)
        {
            menu["mn_" + nations[n]].Icon = n == nation ? new TextBlock { Text = "•" } : null;
            tools.Part<Button>("sb_" + nations[n]).Classes.Set("down", n == nation);
        }
        if (nation < Addresses.NationCount) ShowNation(nation);
    }

    /// <summary>A click on the unit map, original 0x446420 with what the information window shows.</summary>
    private void ClickOnMap(int x, int y, bool right)
    {
        if (x >= Addresses.MapWidth || y >= Addresses.MapHeight) return;
        short code = m.I16(Addresses.Map + x * Addresses.MapColumnBytes + y * 2);
        if (code is >= MapCode.FirstCity and <= MapCode.LastFleet)
        {
            if (MapCode.IsCity(code))
            {
                if (right) game.ShowMercenaries(x, y);
                else game.ShowCity(x, y);
            }
            else if (code <= MapCode.LastArmy)
            {
                if (right) game.ShowArmyUnits(x, y);
                else game.ShowArmy(x, y);
            }
            else if (right) game.ShowFleetUnits(x, y);
            else game.ShowFleet(x, y);
            ShowLines();
        }
        if (Watching) return;
        short news = m.I16(Addresses.LastNews);
        string last = game.NewsLines is [.., var line] ? line : "";
        game.ClickOnMap(selection, x, y, right);
        AfterOrder();
        if (battle is not null) return;
        if (m.I16(Addresses.LastNews) != news || (game.NewsLines is [.., var now] ? now : "") != last) ShowNews();
    }

    /// <summary>Shows what an order has changed: the selected unit's details, its buttons and the map.</summary>
    private void AfterOrder()
    {
        if (!Playing || battle is not null) return;
        ShowTools();
        UnitMap.Paint();
    }

    private void ShowTools()
    {
        bool Own(int address) => m.I16(address) == Current;
        bool army = selection.Army >= 0 && Own(Army.At(selection.Army) + Army.Owner), fleet = selection.Fleet >= 0 && Own(Fleet.At(selection.Fleet) + Fleet.Owner);
        bool city = selection.City >= 0 && Own(City.At(selection.City) + City.Owner);
        UnitMap.ShowTools(army && !fleet, fleet, city, fleet && m.I16(Fleet.At(selection.Fleet) + Fleet.Army) >= 0);
    }

    private void ClearSelection()
    {
        m.SetI16(Addresses.SelectedArmy, -1);
        m.SetI16(Addresses.SelectedFleet, -1);
        (selection.X, selection.Y, selection.City, selection.Army, selection.Fleet) = (-1, -1, -1, -1, -1);
        AfterOrder();
    }

    // ---- Games and turns

    /// <summary>Original 0x45A9E0.</summary>
    private void NewGame(PairScenario? scenario = null, uint? seed = null, bool? jointAlliance = null)
    {
        if (Playing && !Ask("Are you sure you want to start a new game ?")) return;
        if (Playing) CloseWindows();
        CloseBattle();
        GameFiles.LoadData(m, new MemoryStream(files.Data));
        m.SetU32(Addresses.RandomSeed, seed ?? scenario?.Seed ?? NewSeed());
        game.InitialiseNewGame(ScreenHeight, DeskTop - ButtonsHeight);
        savedAs = null;
        if (scenario is null) PickLeaders();
        else scenario.Prepare(m, game, jointAlliance ?? settings.JointAlliance);
        UpdateMenus();
        if (!Playing) return;
        if (m.U8(Record + Nation.Human) == 0) game.Play();
        else game.StartHumanTurn();
    }

    /// <summary>Original 0x4571A8. The computer leads every nation without a tick.</summary>
    private void PickLeaders()
    {
        var view = new FormView(files.Resources.Form("TPickLeaders"));
        (CheckBox Human, TextBox Name)[] rows = [.. nations.Take(Addresses.NationCount).Select(n => n.ToLowerInvariant()).Select(n => (view.Part<CheckBox>("cbx_" + n), view.Part<TextBox>("ed_" + n)))];
        for (int i = 0; i < rows.Length; i++)
        {
            var (human, name) = rows[i];
            int n = Nation.At(i);
            bool alive = m.I16(n + Nation.Unity) != 0;
            string leader = alive ? game.LeaderOf(i) : "";
            (human.IsEnabled, human.IsChecked, name.Text) = (alive, m.U8(n + Nation.Human) != 0, leader);
            name.IsEnabled = human.IsChecked == true;
            human.IsCheckedChanged += (_, _) =>
            {
                name.IsEnabled = human.IsChecked == true;
                if (!name.IsEnabled) name.Text = leader;
                else
                {
                    name.Focus();
                    name.SelectAll();
                }
            };
        }
        ShowModal(view, close =>
        {
            view.On("btn_ok", () =>
            {
                game.SetLeaders([.. rows.Select(r => r.Human.IsChecked == true ? r.Name.Text ?? "" : null)]);
                close();
            });
            view.On("btn_cancel", close);
        });
    }

    private static readonly FilePickerFileType[] SaveTypes = [new("Saved games") { Patterns = ["*.sav", "*.SAV"] }, new("All files") { Patterns = ["*"] }];

    private void Open()
    {
        if (TopLevel.GetTopLevel(this) is not { } top) return;
        var chosen = WaitFor(top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Open", FileTypeFilter = SaveTypes }));
        if (chosen is [var file] && file.TryGetLocalPath() is { } path) OpenSave(path);
    }

    /// <summary>Opens a saved game, original 0x45AAD4. A damaged file changes nothing.</summary>
    public void LoadGame(string path) => Run(() => OpenSave(path));

    private void OpenSave(string path)
    {
        byte[] content;
        try
        {
            content = File.ReadAllBytes(path);
            GameFiles.LoadGame(new GameMemory(), new MemoryStream(content));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentOutOfRangeException)
        {
            Tell($"This saved game cannot be opened. {e.Message}");
            return;
        }
        if (Playing) CloseWindows();
        CloseBattle();
        GameFiles.LoadGame(m, new MemoryStream(content));
        savedAs = path;
        m.SetU8(Addresses.GameSaved, 1);
        UpdateMenus();
        TitleChanged?.Invoke(game.TurnTitle);
        if (m.U8(Addresses.InBattle) != 0) ResumeBattle();
        else if (Playing) game.OpenHumanTurn();
        else Tell("The computer leads all nations in this game. Choose New player from the Game menu to join it.");
    }

    private void Save(string? path)
    {
        if (!Playing) return;
        if (path is null && TopLevel.GetTopLevel(this) is { } top)
            path = WaitFor(top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { Title = "Save As", DefaultExtension = "sav", FileTypeChoices = SaveTypes }))?.TryGetLocalPath();
        if (path is not null) SaveGame(path);
    }

    /// <summary>Saves the game in the original's format. The file is complete before it replaces an older one.</summary>
    public void SaveGame(string path)
    {
        StorePlaces();
        try
        {
            WriteSave(path);
            savedAs = path;
            m.SetU8(Addresses.GameSaved, 1);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Tell($"The game could not be saved. {e.Message}");
        }
    }

    private void WriteSave(string path)
    {
        string fresh = path + ".new";
        using (FileStream file = File.Create(fresh)) GameFiles.SaveGame(m, file, new WindowPlacement(0, 0, (short)Math.Min(short.MaxValue, Bounds.Height), (short)Math.Min(short.MaxValue, Bounds.Width)));
        File.Move(fresh, path, overwrite: true);
    }

    /// <summary>Original 0x45B0A8.</summary>
    private void EndTurn()
    {
        if (game.EndTurnWarnings() is { Count: > 0 } warnings && !AskToEndTurn(warnings)) return;
        AdvanceFromPlayerTurn();
    }

    private bool AskToEndTurn(IReadOnlyList<string> warnings)
    {
        bool end = false;
        var view = new FormView(files.Resources.Form("TToEndTurn"));
        view.Children.Add(Look.At(new Border { Background = Brushes.White, Width = 376, Height = 116 }, 22, 22));
        for (int i = 0; i < warnings.Count; i++) view.Children.Add(Look.At(new TextBlock { Text = warnings[i], FontSize = Look.SmallLetterSize, Padding = new Thickness(0, Look.Drop, 0, 0) }, 28, 24 + i * 16));
        ShowModal(view, close =>
        {
            view.On("btn_ok", () =>
            {
                end = true;
                close();
            });
            view.On("Button1", close);
        });
        return end;
    }

    public bool MayQuit()
    {
        if (Playing && !Ask("Are you sure you want to quit ?")) return false;
        StopWatching();
        return true;
    }

    // ---- Waiting

    /// <summary>Shows a window that must be answered first, and returns when it has been closed.</summary>
    private void ShowModal(Control inside, Action<Action> prepare, string? caption = null)
    {
        var frame = new DispatcherFrame();
        var window = new InnerWindow(caption ?? (inside as FormView)?.Form.Text("Caption") ?? "OpenIC2", inside);
        var cover = new Canvas { Background = Brushes.Transparent, Children = { window } };
        double left = inside is FormView form ? form.Form.Number("Left") - 190 : Math.Max(0, (modals.Bounds.Width - inside.Width) / 2);
        Look.At(window, Math.Max(10, left), inside is FormView ? 70 : Math.Max(60, modals.Bounds.Height / 3));
        prepare(() => frame.Continue = false);
        modals.Children.Add(cover);
        cover.KeyDown += (_, e) => e.Handled |= e.Key == Key.Escape;
        // Return presses OK, unless the player is typing.
        Look.Later(() =>
        {
            if (window.IsAttachedToVisualTree() && TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is not TextBox)
                window.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Content is "OK" or "Yes" or "Make more moves")?.Focus();
        });
        try
        {
            Dispatcher.UIThread.PushFrame(frame);
        }
        finally
        {
            modals.Children.Remove(cover);
            Focus();
        }
    }

    private static T WaitFor<T>(Task<T> task)
    {
        var frame = new DispatcherFrame();
        task.ContinueWith(_ => Dispatcher.UIThread.Post(() => frame.Continue = false), TaskScheduler.Default);
        Dispatcher.UIThread.PushFrame(frame);
        return task.GetAwaiter().GetResult();
    }

    private bool Message(string text, bool question)
    {
        bool yes = false;
        var view = new Canvas { Width = 400, Height = 120, Background = Look.Face };
        view.Children.Add(Look.At(new TextBlock { Text = text, Width = 360, TextWrapping = TextWrapping.Wrap }, 20, 16));
        ShowModal(view, close =>
        {
            void Add(string caption, double left, bool answer)
            {
                var button = new Button { Content = caption, Width = 80, Height = 25, IsDefault = answer || !question, IsCancel = !answer };
                button.Click += (_, _) =>
                {
                    yes = answer;
                    close();
                };
                view.Children.Add(Look.At(button, left, 82));
            }
            if (question)
            {
                Add("Yes", 100, true);
                Add("No", 220, false);
            }
            else Add("OK", 160, false);
        }, "Imperial Conquest 2");
        return yes;
    }

    public void Notice(string text) => Run(() => Tell(text));

    private void Tell(string text) => Message(text, question: false);

    // ---- What the rules ask for

    public bool Confirm(string question) => Watching || Ask(question);
    private bool Ask(string question) => Message(question, question: true);
    public void Refuse(string message)
    {
        if (Watching) pilot?.Seat.Refuse(message);
        else Tell(message);
    }
    public void PlaySound(int number)
    {
        if (Hurry || fighting) return;
        string? file = files.Sound(number);
        if (battle is not null && OperatingSystem.IsWindows())
        {
            pendingBattleSound = file;
            return;
        }
        bool walks = battle is null && mapWindow.IsVisible && Playing && m.U8(Record + Nation.Human) != 0;
        // The original draws the square a unit leaves and the one it enters, and the mark around it is gone until it arrives.
        if (walks && settings.Speed > 0) UnitMap.Paint(marked: false);
        Sounds.Play(file);
        // The original does nothing until a sound has ended. That alone gives a walk its pace.
        TimeSpan length = Sounds.Length(file);
        Wait(walks && length < ShortestStep ? ShortestStep : length);
    }
    public void NationEnabled(int nation) => SetNation(nation, true);
    public void NationDisabled(int nation) => SetNation(nation, false);

    public void RefreshWindows()
    {
        if (!mapWindow.IsVisible || !Playing) return;
        if (UnitMap.OpponentView is not null && Hidden) return;
        UnitMap.Paint();
        if (UnitMap.OpponentView is not null) ShowNews();
        else ShowNation(Current);
    }

    /// <summary>A turn begins. For a human player the windows open, original 0x45AC5C; for the computer only the title tells.</summary>
    public void TurnStarts()
    {
        TitleChanged?.Invoke(game.TurnTitle);
        if (m.U8(Record + Nation.Human) == 0)
        {
            if (UnitMap.OpponentView is not null && infoWindow.IsVisible && !Hidden) ShowNews();
            return;
        }
        EndOpponentView();
        UpdateMenus();
        (selection.X, selection.Y, selection.City, selection.Army, selection.Fleet) = (-1, -1, -1, -1, -1);
        OpenWindows();
        SelectNation(Current);
        ShowNews();
    }

    public void Pause(int tenths)
    {
        if (fighting) return;
        ShowBattle();
        Wait(TimeSpan.FromMilliseconds(tenths * 100));
    }

    /// <summary>
    /// A step lasts at least this long. Its sounds take 0.02 and 0.05 seconds, but the original also had to open the sound device each time, which
    /// is not known for a computer of 1996. This is a choice, not a measurement.
    /// </summary>
    private static readonly TimeSpan ShortestStep = TimeSpan.FromMilliseconds(60);

    /// <summary>Lets the windows show what has happened before the rules go on.</summary>
    private void Wait(TimeSpan time)
    {
        if (time <= TimeSpan.Zero || Hurry || settings.Speed <= 0) return;
        var frame = new DispatcherFrame();
        DispatcherTimer.RunOnce(() => frame.Continue = false, time / settings.Speed);
        Dispatcher.UIThread.PushFrame(frame);
        HoldStill();
    }

    public void HumanLeaderFalls(int nation)
    {
        TellOfFall(nation);
        game.LeaveToComputer();
        if (Playing) return;
        CloseWindows();
        EndOpponentView();
        UpdateMenus();
    }
}
