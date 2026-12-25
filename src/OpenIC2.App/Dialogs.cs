using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;
using OpenIC2.Engine;
using OpenIC2.Original;

namespace OpenIC2.App;

/// <summary>The dialogs: the original's windows connected to the engine's dialogs, which hold the rules.</summary>
public sealed partial class MainView
{
    /// <summary>Orders for the selected unit or city, and those for the whole nation. False for a name that is none of them.</summary>
    private bool DoOrder(string name)
    {
        switch (name)
        {
            case "mn_Supplyarmy" or "sb_supplyarmy": Open(game.SupplyArmy(selection), "TAFSupply", ShowSupply); break;
            case "mn_Supplyfleet" or "sb_supplyfleet": Open(game.SupplyFleet(selection), "TAFSupply", ShowSupply, "Supply fleet"); break;
            case "mn_Recruitmercs" or "sb_recruitmercs": Open(game.HireMercenaries(selection), "TRecruitMercs", ShowMercenaries); break;
            case "mn_Transferunit" or "sb_transferunit": Open(game.TransferBetweenArmies(selection), "TArmyToArmy", ShowArmies); break;
            case "mn_Splitarmy" or "sb_splitarmy": Open(game.SplitArmy(selection), "TArmyToArmy", ShowArmies, "Split army"); break;
            case "mn_Transferships" or "sb_transferships": Open(game.TransferBetweenFleets(selection), "TFleetToFleet", ShowFleets); break;
            case "mn_Splitfleet" or "sb_splitfleet": Open(game.SplitFleet(selection), "TFleetToFleet", ShowFleets, "Split fleet"); break;
            case "mn_Changeunits" or "sb_changeunit": Open(game.ChangeUnits(selection), "TChangeArmyUnits", ShowUnits); break;
            case "mn_Repairfleet" or "sb_repairfleet": Open(game.RepairFleet(selection), "TRepairFleet", ShowRepair); break;
            case "mn_Fortifycity" or "sb_fortifycity": Open(game.Fortify(selection), "TFortifyCity", ShowFortify, $"Fortify {(selection.City < 0 ? "city" : game.CityNameOf(selection.City))}"); break;
            case "mn_Buildfleet" or "sb_Newfleet": Open(game.BuildNewFleet(), "TBuildFleet", ShowBuildFleet); break;
            case "mn_Newunit" or "sb_Newunit": Open(game.Recruiting(), "TArmyRecruits", ShowRecruits); break;
            case "mn_Politics" or "sb_Pols": Open(game.Politics(), "TPolitics", ShowPolitics); break;
            case "mn_Taxation" or "sb_Tax": Open(game.ChangeTax(), "TChangeTax", ShowTax); break;
            case "mn_Joinarmies" or "sb_joinarmies": game.JoinArmies(selection); break;
            case "mn_Joinfleets" or "sb_joinfleets": game.JoinFleets(selection); break;
            case "mn_Disbandarmy" or "sb_disbandarmy": game.DisbandArmy(selection); break;
            case "mn_Scuttlefleet" or "sb_scuttle": game.ScuttleFleet(selection); break;
            case "mn_Balancesheet" or "sb_Balance": ShowBalance(); return true;
            case "mn_Findcity" or "sb_findcity": FindCity(); return true;
            case "mn_Newplayer": NewPlayer(); return true;
            case "mn_Newnation":
                if (!Confirm("Are you sure you want to lead a different nation ?")) return true;
                game.LeaveNation();
                NewPlayer();
                return true;
            case "mn_Abdicate":
                StorePlaces();
                game.Abdicate();
                if (!Playing) CloseWindows();
                UpdateMenus();
                return true;
            case "mn_About":
                Tell($"OpenIC2 {typeof(MainView).Assembly.GetName().Version?.ToString(3)}, an open port of Imperial Conquest 2 (1996). It uses your own copy of the original game. Free software under the GNU GPL, version 3 or later, without any warranty.");
                return true;
            default: return false;
        }
        AfterOrder();
        ShowSelected();
        return true;
    }

    /// <summary>The details of the selected unit or city, original 0x446EF4.</summary>
    private void ShowSelected()
    {
        if (!Playing || battle is not null || selection.X < 0) return;
        short code = m.I16(Addresses.Map + selection.X * Addresses.MapColumnBytes + selection.Y * 2);
        if (selection.City >= 0) game.ShowCity(selection.X, selection.Y);
        else if (selection.Fleet >= 0 && MapCode.IsFleet(code)) game.ShowFleet(selection.X, selection.Y);
        else if (selection.Army >= 0 && MapCode.IsArmy(code)) game.ShowArmy(selection.X, selection.Y);
        else return;
        ShowLines();
    }

    /// <summary>Original 0x45B148. If nobody plays afterwards, the game is over.</summary>
    private void NewPlayer()
    {
        PickLeaders();
        UpdateMenus();
        if (!Playing) CloseWindows();
        else if (m.U8(Record + Nation.Human) == 0)
        {
            CloseWindows();
            game.EndTurn();
        }
        else if (!mapWindow.IsVisible) game.OpenHumanTurn();
        else SelectNation(Current);
    }

    /// <summary>
    /// Opens a dialog and stays in it until it closes. The function connects the window with the dialog and returns what brings the window
    /// up to date.
    /// </summary>
    private void Open<T>(T? dialog, string form, Func<FormView, T, Action> connect, string? caption = null) where T : Dialog
    {
        if (dialog is null) return;
        var view = new FormView(files.Resources.Form(form));
        ShowModal(view, close =>
        {
            Action update = connect(view, dialog);
            view.Covered = () => modals.Children.LastOrDefault() is { } top && !top.GetVisualDescendants().Contains(view);
            view.Done += After;
            foreach (Control part in view.All())
            {
                if (part is Arrows arrows) arrows.Pressed += _ => After();
                if (part is ListBox list) list.SelectionChanged += (_, _) => After();
                if (part is Slider slider) slider.ValueChanged += (_, _) => After();
            }
            if (view.Has("btn_cancel")) view.On("btn_cancel", dialog.Cancel);
            After();
            void After()
            {
                if (updating) return;
                updating = true;
                if (dialog.Closed) close();
                else update();
                updating = false;
            }
        }, caption);
    }

    private bool updating;

    private static HashSet<int> Chosen(ListBox list) => [.. list.Selection.SelectedIndexes];

    /// <summary>Shows the lines of a list and keeps the chosen one, or none if the lines are new.</summary>
    private static void Fill(ListBox list, IReadOnlyList<string> lines)
    {
        if (list.ItemsSource is IEnumerable<string> old && old.SequenceEqual(lines)) return;
        list.ItemsSource = lines.ToArray();
    }

    private static void SetLabels(FormView view, IReadOnlyList<string> figures, params string[] labels)
    {
        for (int i = 0; i < labels.Length; i++) view.SetLabel(labels[i], i < figures.Count ? figures[i] : "");
    }

    /// <summary>Two pairs of arrows, for small and for large steps.</summary>
    private static void Steps(FormView view, string small, string large, Action<bool, bool> change)
    {
        view.Part<Arrows>(small).Pressed += down => change(false, down);
        view.Part<Arrows>(large).Pressed += down => change(true, down);
    }

    private Action ShowFortify(FormView view, Game.FortifyDialog d)
    {
        Steps(view, "ud_1s", "ud_10s", d.Change);
        view.On("btn_ok", d.Accept);
        return () => SetLabels(view, d.Figures, "lbl_initfort", "lbl_newfort", "lbl_cost");
    }

    private Action ShowRepair(FormView view, Game.RepairDialog d)
    {
        Steps(view, "ud_1s", "ud_10s", d.Change);
        view.On("btn_ok", d.Accept);
        return () => SetLabels(view, d.Figures, "lbl_initrep", "lbl_newrep", "lbl_cost");
    }

    private Action ShowBuildFleet(FormView view, Game.BuildFleetDialog d)
    {
        Steps(view, "ud_1s", "ud_10s", d.Change);
        view.On("btn_ok", d.Accept);
        return () => SetLabels(view, d.Figures, "lbl_ships", "lbl_initcost", "lbl_runcost", "lbl_capacity");
    }

    private Action ShowTax(FormView view, Game.TaxDialog d)
    {
        var slider = view.Part<Slider>("tb_settax");
        slider.Value = d.Numbers[0];
        slider.ValueChanged += (_, _) => d.Set((int)slider.Value);
        view.On("btn_ok", d.Accept);
        return () => SetLabels(view, d.Figures, "lbl_oldtax", "lbl_oldincome", "lbl_newtax", "lbl_newincome");
    }

    private Action ShowRecruits(FormView view, Game.RecruitsDialog d)
    {
        ListBox cities = view.Part<ListBox>("lbx_cities"), units = view.Part<ListBox>("lbx_units");
        string[] types = ["btn_litinf", "btn_hvyinf", "btn_archers", "btn_litcav", "btn_hvycav"];
        for (int i = 0; i < types.Length; i++)
        {
            int type = i;
            view.On(types[i], () => d.ChooseType(type));
        }
        Steps(view, "ud_100s", "ud_1000s", d.ChangeSize);
        Fill(cities, d.Lists[0]);
        cities.SelectedIndex = d.Shown;
        cities.SelectionChanged += (_, _) =>
        {
            if (!updating && cities.SelectedIndex >= 0) d.ChooseCity(cities.SelectedIndex);
        };
        view.On("btn_recruit", d.RecruitUnit);
        view.On("btn_mobilize", () => d.Mobilise(Chosen(units)));
        view.On("btn_disband", () => d.Disband(Chosen(units)));
        view.On("btn_ok", d.Accept);
        return () =>
        {
            SetLabels(view, d.Figures, "lbl_create", "lbl_cityat", "lbl_newunit", "lbl_initcost", "lbl_runcost");
            Fill(cities, d.Lists[0]);
            if (d.Shown < cities.ItemCount) cities.SelectedIndex = d.Shown;
            Fill(units, d.Lists[1]);
        };
    }

    private Action ShowMercenaries(FormView view, Game.MercenariesDialog d)
    {
        var units = view.Part<ListBox>("lbx_mercs");
        units.SelectionChanged += (_, _) =>
        {
            if (!updating) d.Choose(units.SelectedIndex);
        };
        view.On("btn_recruit", d.Recruit);
        view.On("btn_ok", d.Accept);
        return () =>
        {
            SetLabels(view, d.Figures, "lbl_city", "lbl_cost");
            Fill(units, d.Lists[0]);
        };
    }

    private Action ShowSupply(FormView view, Game.SupplyDialog d)
    {
        bool forArmy = d.Numbers[0] != 0;
        if (!forArmy)
        {
            SetLabels(view, ["Fleet's", "Fleet's"], "lbl_armyfleet", "lbl_afmoney");
        }
        var providers = view.Part<ListBox>("lbx_providers");
        Fill(providers, d.Lists[0]);
        view.Part<Control>("bev_listbox").IsVisible = providers.IsVisible = d.Lists[0].Count > 1;
        providers.SelectedIndex = 0;
        providers.SelectionChanged += (_, _) =>
        {
            if (!updating && providers.SelectedIndex >= 0) d.ChooseProvider(providers.SelectedIndex);
        };
        Steps(view, "ud_supp10", "ud_supp100", d.ChangeSupplies);
        Steps(view, "ud_buy10", "ud_buy100", d.ChangeBuying);
        Steps(view, "ud_mon10", "ud_mon100", d.ChangeMoney);
        view.On("btn_buy", d.Buy);
        view.On("btn_ok", d.Accept);
        return () =>
        {
            SetLabels(view, d.Figures, "lbl_prvsupps", "lbl_afsupps", "lbl_buysupplies", "lbl_buycost", "lbl_natbal", "lbl_money");
            int city = d.Numbers[7];
            SetLabels(view, city < 0 ? ["Supplies on", "fleet", "Fleet's", "money"] : ["Supplies at", game.CityNameOf(city), "National", "balance"],
                "lbl_onat", "lbl_prvname", "lbl_natfltno1", "lbl_natfltno2");
            bool own = d.Numbers[1] != 0;               // original 0x43EFAC: supplies of one's own are free, others are bought
            foreach (string part in (string[])["ud_supp10", "ud_supp100", "lbl_suppno1", "lbl_suppno2", "ud_mon10", "ud_mon100", "lbl_natfltno1", "lbl_natfltno2",
                "lbl_natfltno3", "lbl_natfltno4", "lbl_natbal", "bvl_nfno1", "bvl_nfno2", "bvl_nfno4"]) view.Part<Control>(part).IsVisible = own;
            foreach (string part in (string[])["btn_buy", "ud_buy10", "ud_buy100", "lbl_buyno1", "lbl_buyno2", "lbl_buyno3", "lbl_buyno4", "lbl_buyno5", "lbl_buyno6",
                "lbl_buysupplies", "lbl_buycost", "bvl_buyno1", "bvl_buyno2", "bvl_buyno3", "bvl_buyno4", "bvl_buyno5"]) view.Part<Control>(part).IsVisible = !own;
        };
    }

    private Action ShowArmies(FormView view, Game.ArmiesDialog d)
    {
        ListBox first = view.Part<ListBox>("lbx_units1"), second = view.Part<ListBox>("lbx_units2");
        Steps(view, "ud_supp10", "ud_supp100", d.ChangeSupplies);
        Steps(view, "ud_mon10", "ud_mon100", d.ChangeMoney);
        view.On("btn_transfer1", () => d.Transfer(true, Chosen(first)));
        view.On("btn_transfer2", () => d.Transfer(false, Chosen(second)));
        view.On("btn_disband1", () => d.Disband(true, Chosen(first)));
        view.On("btn_disband2", () => d.Disband(false, Chosen(second)));
        view.On("btn_ok", d.Accept);
        return () =>
        {
            SetLabels(view, d.Figures, "lbl_army1supp", "lbl_army1mon", "lbl_army2supp", "lbl_army2mon", "lbl_army1", "lbl_army2");
            Fill(first, d.Lists[0]);
            Fill(second, d.Lists[1]);
        };
    }

    private Action ShowFleets(FormView view, Game.FleetsDialog d)
    {
        Steps(view, "ud_ships1", "ud_ships10", d.ChangeShips);
        Steps(view, "ud_supply10", "ud_supply100", d.ChangeSupplies);
        Steps(view, "ud_money10", "ud_money100", d.ChangeMoney);
        view.On("btn_ok", d.Accept);
        return () => SetLabels(view, d.Figures, "lbl_flt1ships", "lbl_flt2ships", "lbl_flt1supply", "lbl_flt1money", "lbl_flt2supply", "lbl_flt2money");
    }

    private Action ShowUnits(FormView view, Game.UnitsDialog d)
    {
        var units = view.Part<ListBox>("lbx_units");
        view.On("btn_join", () => d.Join(Chosen(units)));
        view.On("btn_disband", () => d.Disband(Chosen(units)));
        view.On("btn_rename", () =>
        {
            d.Rename(Chosen(units));
            Open(d.Child as Game.RenameDialog is { Closed: false } child ? child : null, "TRenameArmyUnit", (v, c) =>
            {
                v.On("btn_ok", () => c.Accept(v.Part<TextBox>("ed_newname").Text ?? ""));
                return () => SetLabels(v, c.Figures, "lbl_oldname");
            });
        });
        view.On("btn_split", () =>
        {
            d.Split(Chosen(units));
            Open(d.Child as Game.SplitDialog is { Closed: false } child ? child : null, "TSplitArmyUnit", (v, c) =>
            {
                v.SetLabel("lbl_oldunit", c.UnitName);
                Steps(v, "ud_100s", "ud_1000s", c.Change);
                v.On("btn_ok", c.Accept);
                return () => SetLabels(v, c.Figures, "lbl_unit1", "lbl_unit2");
            });
        });
        view.On("btn_ok", d.Accept);
        return () => Fill(units, d.Lists[0]);
    }

    private Action ShowPolitics(FormView view, Game.PoliticsDialog d)
    {
        // A row of four options for each nation, from top to bottom.
        RadioButton[][] rows = [.. view.Form.Parts.Where(p => p.Class == "TGroupBox").OrderBy(p => p.Number("Top"))
            .Select(row => row.Parts.Where(p => p.Class == "TRadioButton").OrderBy(p => p.Number("Left")).Select(p => view.Part<RadioButton>(p.Name)).ToArray())];
        for (int n = 0; n < rows.Length; n++)
        {
            bool open = n != Current && m.I16(Nation.At(n) + Nation.Unity) > 0;
            for (int r = 0; r < rows[n].Length; r++)
            {
                (int nation, int relation) = (n, r);
                rows[n][r].IsEnabled = open;
                rows[n][r].Click += (_, _) => view.Do(() => d.Propose(nation, relation));
            }
        }
        view.On("btn_ok", d.Accept);
        return () =>
        {
            for (int n = 0; n < rows.Length; n++)
                for (int r = 0; r < rows[n].Length; r++) rows[n][r].IsChecked = d.Numbers[n] == r && n != Current;
        };
    }

    private void ShowBalance()
    {
        var view = new FormView(files.Resources.Form("TBalanceSheet"));
        SetLabels(view, game.BalanceSheet(), "lbl_tax", "lbl_tribute", "lbl_trade", "lbl_totrev", "lbl_admin", "lbl_fleets", "lbl_recruits", "lbl_regs", "lbl_mercs",
            "lbl_totexp", "lbl_balance", "lbl_debtlimit");
        ShowModal(view, close => view.On("btn_ok", close));
    }

    private void TellOfFall(int nation)
    {
        var view = new FormView(files.Resources.Form("THumanFalls"));
        SetLabels(view, game.FallenLeaderReport(), "lbl_result1", "lbl_result2", "lbl_changes", "lbl_nat1", "lbl_pop1", "lbl_cities1", "lbl_money1", "lbl_nat2", "lbl_pop2",
            "lbl_cities2", "lbl_money2");
        ShowModal(view, close => view.On("btn_ok", close));
    }

    private void FindCity()
    {
        var view = new FormView(files.Resources.Form("TFindCity"));
        var list = view.Part<ListBox>("lbx_cities");
        IReadOnlyList<(int City, string Name)> cities = [];
        void Choose(int nation)
        {
            cities = game.CitiesOf(nation);
            list.ItemsSource = cities.Select(c => c.Name).ToArray();
            view.SetLabel("lbl_nat", game.NationNameOf(nation));
        }
        for (int n = 0; n < Addresses.NationCount; n++)
        {
            int nation = n;
            view.On("btn_" + nations[n].ToLowerInvariant(), () => Choose(nation));
        }
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedIndex < 0) return;
            game.CentreOnCity(cities[list.SelectedIndex].City, (int)UnitMap.Width, (int)UnitMap.Height);
            UnitMap.Restore();
            Area.Add(marks.ShowCity(cities[list.SelectedIndex].City));
        };
        Choose(Current);
        ShowModal(view, close => view.On("btn_ok", close));
    }
}
