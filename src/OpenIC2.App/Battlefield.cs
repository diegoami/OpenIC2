using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using OpenIC2.Engine;
using OpenIC2.Original;

namespace OpenIC2.App;

/// <summary>The battle map: 14 by 12 squares and a row of buttons.</summary>
public sealed class BattleView : DockPanel
{
    private const int Square = 32, Ground = 15, Mark = 16, DefenderSigns = 20, Kinds = 15;
    private readonly Picture[] pictures;
    private readonly Image image = Look.PointByPoint(new Image { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top });

    public event Action<int, int, bool>? Clicked;

    public BattleView(FormObject form)
    {
        pictures = Picture.FromImageList(form.Part("BatMapList"));
        Tools = new FormView(new FormObject("", "buttons", new Dictionary<string, object?>(), form.Part("Panel1").Parts)) { Height = 30, HorizontalAlignment = HorizontalAlignment.Left };
        (Width, Height) = (Game.Battle.Width * Square, Game.Battle.Height * Square + 30);
        SetDock(Tools, Dock.Top);
        Children.AddRange([Tools, image]);
        image.PointerPressed += (_, e) =>
        {
            Point p = e.GetPosition(image);
            bool right = e.GetCurrentPoint(image).Properties.IsRightButtonPressed;
            Look.Later(() => Clicked?.Invoke((int)p.X / Square, (int)p.Y / Square, right));
        };
    }

    public FormView Tools { get; }
    public Picture? Shown { get; private set; }

    public void Click(int x, int y, bool rightButton = false) => Clicked?.Invoke(x, y, rightButton);

    /// <summary>Paints the squares, original 0x4371E4, and marks some of them, original 0x437294.</summary>
    public void Paint(Game.Battle battle, IEnumerable<(short X, short Y)> marked, Func<uint, uint> attacker, Func<uint, uint> defender)
    {
        var surface = new Surface(Game.Battle.Width * Square, Game.Battle.Height * Square);
        for (int x = 0; x < Game.Battle.Width; x++)
            for (int y = 0; y < Game.Battle.Height; y++)
            {
                int sign = battle.SquareContent(x, y);
                if (sign is >= 0 and < Kinds) surface.Draw(pictures[sign], x * Square, y * Square, Blend.Copy, attacker);
                else if (sign is >= DefenderSigns and < DefenderSigns + Kinds) surface.Draw(pictures[sign - DefenderSigns], x * Square, y * Square, Blend.Copy, defender);
                else surface.Draw(pictures[Ground], x * Square, y * Square);
            }
        foreach (var (x, y) in marked) surface.Draw(pictures[Mark], x * Square, y * Square, Blend.Erase);
        Shown = surface.Picture;
        image.Source = Surface.ToBitmap(Shown);
        (image.Width, image.Height) = (Shown.Width, Shown.Height);
    }
}

public sealed partial class MainView
{
    private Game.Battle? battle;
    private InnerWindow? battleWindow;
    private bool battleOver, takeOver;
    private bool fighting;          // a fast battle, without a battle map
    private string? pendingBattleSound;

    /// <summary>The battle map while there is a battle.</summary>
    public BattleView? Battlefield => battleWindow?.Inside as BattleView;

    /// <summary>
    /// Original 0x45C178. The battle goes on until a player has to act; what comes after it waits until the order that led to it has
    /// returned.
    /// </summary>
    public void StartBattle()
    {
        if (settings.FastBattles || (Watching && Hidden))
        {
            if (areaWindow.IsVisible) CloseWindows();
            CloseBattle();
            fighting = true;
            battle = game.BattleMap();
            battle.Start();
            return;
        }
        OpenAndStart();
    }

    /// <summary>The computer general leads whichever side has to act, until one has won.</summary>
    private void FightFast()
    {
        for (int turn = 0; turn < 100 && !battleOver; turn++) battle!.LetComputerLead();
        if (battleOver) return;
        OpenAndStart();             // never seen: then the player goes on by hand
    }

    private void OpenAndStart()
    {
        OpenBattlefield();
        battle!.Start();
        m.SetI16(Addresses.LastInfoLine, -1);
        ShowBattle();
    }

    /// <summary>A battle from a saved game is always shown, because it is already under way.</summary>
    private void ResumeBattle() => OpenAndStart();

    private void OpenBattlefield()
    {
        if (areaWindow.IsVisible) CloseWindows();
        // Several armies of a nation can attack in one turn. The original has one battle map, which then shows the last battle; the others are not fought.
        CloseBattle();
        battle = game.BattleMap();
        var view = new BattleView(files.Resources.Form("TBattleMap"));
        view.Clicked += (x, y, right) => InBattle(b => b.Click(x, y, right));
        view.Tools.On("sb_unitmoves", () => InBattle(b => b.ShowMoves()));
        view.Tools.On("sb_friendlyunits", () => InBattle(b => b.ShowOwnUnits()));
        view.Tools.On("sb_enemyunits", () => InBattle(b => b.ShowEnemyUnits()));
        view.Tools.On("sb_cancel", () => InBattle(b => b.ClearSelection()));
        view.Tools.On("sb_endturn", () => InBattle(b => b.EndTurn()));
        view.Tools.On("sb_compgen", () => InBattle(b => b.LetComputerLead()));
        view.Tools.On("sb_surrender", () => InBattle(b => b.Surrender()));
        view.Tools.On("sb_pauses", () => InBattle(_ => Open(game.BattlePauses(), "TBattleDelays", ShowPauses)));
        // A click on either window while the computer leads the player's army takes the command back.
        view.AddHandler(PointerPressedEvent, (_, _) => takeOver = true, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        battleWindow = new InnerWindow("Battlefield", view) { Place = new Point(2, 0) };
        desk.Children.Add(battleWindow);
        (Information.Width, Information.Height) = (330, 400);
        infoWindow.Place = new Point(462, 0);
        infoWindow.IsVisible = true;
        UpdateMenus();
    }

    /// <summary>For the player's orders in a battle.</summary>
    private void InBattle(Action<Game.Battle> order) => Run(() =>
    {
        if (battle is null || battleOver) return;
        takeOver = false;
        order(battle);
        ShowBattle();
    });

    /// <summary>Brings the battle map and the information window up to date.</summary>
    private void ShowBattle()
    {
        if (battle is null || Battlefield is null || battleWindow is null) return;
        List<(short X, short Y)> marked = [.. battle.Fighting];
        if (marked.Count == 0 && m.I16(Addresses.BattleCursor) >= 0) marked.Add((m.I16(Addresses.BattleCursor), m.I16(Addresses.BattleCursor + 2)));
        Func<uint, uint> Side(int side) => UnitMap.Colours(m.I16(Army.At(m.I16(Addresses.BattleWords + side * 2)) + Army.Owner));
        Battlefield.Paint(battle, marked, Side(0), Side(1));
        battleWindow.Title = battle.Title;
        Information.Show(battle.Information, news: false);
    }

    public void BattleTurnEnds() => ShowBattle();

    public void BattleActionCompleted()
    {
        if (pendingBattleSound is not { } file) return;
        pendingBattleSound = null;
        ShowBattle();
        if (settings.Speed == NoPauses)
        {
            Sounds.Play(file);
            return;
        }
        // Keep processing window events while the cue plays to the end.
        WaitFor(Task.Run(() => Sounds.PlayWindowsToEnd(file)));
        HoldStill();
    }

    public bool TakeOver()
    {
        if (fighting) return false;
        Avalonia.Threading.Dispatcher.UIThread.RunJobs(Avalonia.Threading.DispatcherPriority.Input);
        bool now = takeOver;
        takeOver = false;
        return now;
    }

    public void BattleEnds() => battleOver = true;

    private void CloseBattle()
    {
        if (battleWindow is not null) desk.Children.Remove(battleWindow);
        (battle, battleWindow, battleOver, fighting) = (null, null, false, false);
        pendingBattleSound = null;
        infoWindow.IsVisible = false;
    }

    /// <summary>The result of a battle, perhaps talks about peace, and the game goes on: original 0x45C1C8.</summary>
    private void ConcludeBattle()
    {
        CloseBattle();
        Game.BattleOverDialog result = game.EndBattle();
        ShowResult(result);
        if (result.Next is Game.PeaceOfferDialog offer) ShowOffer(offer);
        if (result.Next is Game.SettlementDialog terms)
            Open(terms, "THvHBatPols", (view, d) =>
            {
                Steps(view, "ud_100s", "ud_1000s", d.Change);
                view.On("btn_ok", d.Accept);
                return () =>
                {
                    // The terms come first, one or three of them, and then six figures that change.
                    int count = d.Figures.Count - 6;
                    SetLabels(view, [.. d.Figures.Take(count)], "lbl_result1", "lbl_terms1", "lbl_terms2", "lbl_terms3");
                    SetLabels(view, [.. d.Figures.Skip(count)], "lbl_nat1", "lbl_give1", "lbl_mon1", "lbl_nat2", "lbl_give2", "lbl_mon2");
                };
            });
        UpdateMenus();
        if (m.U8(Record + Nation.Human) == 0) game.Play();
        else
        {
            OpenWindows();
            ShowNews();
        }
    }

    private void ShowResult(Game.BattleOverDialog result) => Open(result, "TBattleOver", (view, d) =>
    {
        string[] labels = ["lbl_victory", "lbl_winner", .. Enumerable.Range(1, 12).Select(i => $"lbl_no{i}"), "lbl_loser", .. Enumerable.Range(13, 6).Select(i => $"lbl_no{i}"), "lbl_money", "lbl_supply"];
        SetLabels(view, d.Figures, labels);
        view.On("btn_ok", d.Accept);
        if (Watching) PressLater(view, "btn_ok");
        return () => { };
    });

    private void ShowOffer(Game.PeaceOfferDialog offer) => Open(offer, "TBattlePols", (view, d) =>
    {
        SetLabels(view, d.Figures, "lbl_result1", "lbl_terms1", "lbl_terms2", "lbl_terms3");
        view.On("btn_yes", d.Accept);
        view.On("btn_no", d.Cancel);
        if (Watching) PressLater(view, pilot?.Accepts(d) != false ? "btn_yes" : "btn_no");
        return () => { };
    });

    private Action ShowPauses(FormView view, Game.PausesDialog d)
    {
        Steps(view, "ud_shot1", "ud_shot10", (large, down) => d.Change(attacks: false, large, down));
        Steps(view, "ud_attack1", "ud_attack10", (large, down) => d.Change(attacks: true, large, down));
        view.On("btn_ok", d.Accept);
        return () => SetLabels(view, d.Figures, "lbl_shot", "lbl_attack");
    }
}
