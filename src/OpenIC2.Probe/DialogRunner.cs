using System.Text.Json;
using OpenIC2.Engine;

/// <summary>Opens one of the port's dialogs and presses its buttons, as the harness asks.</summary>
static class DialogRunner
{
    public static Dialog? Open(Game game, MapSelection map, string name) => name switch
    {
        "fortify" => game.Fortify(map),
        "repair" => game.RepairFleet(map),
        "tax" => game.ChangeTax(),
        "build" => game.BuildNewFleet(),
        "recruits" => game.Recruiting(),
        "mercenaries" => game.HireMercenaries(map),
        "politics" => game.Politics(),
        "units" => game.ChangeUnits(map),
        "armies" => game.TransferBetweenArmies(map),
        "split army" => game.SplitArmy(map),
        "fleets" => game.TransferBetweenFleets(map),
        "split fleet" => game.SplitFleet(map),
        "supply army" => game.SupplyArmy(map),
        "supply fleet" => game.SupplyFleet(map),
        _ => throw new ArgumentException("unknown dialog"),
    };

    public static void Press(Dialog dialog, JsonElement order)
    {
        string button = order[0].GetString()!;
        JsonElement a = order[2];
        int Int(int i) => a[i].GetInt32();
        bool Flag(int i) => a[i].GetInt32() != 0;
        // The harness does not know how long a list is; a player can only pick lines that are there.
        HashSet<int> Chosen(int i, int list = 0) => [.. a[i].EnumerateArray().Select(x => x.GetInt32()).Where(line => line < dialog.Lists[list].Count)];
        int Line() => Int(0) < dialog.Lists[0].Count ? Int(0) : -1;

        switch (dialog, button)
        {
            case (Game.FortifyDialog d, "change"): d.Change(Flag(0), Flag(1)); break;
            case (Game.FortifyDialog d, "ok"): d.Accept(); break;
            case (Game.RepairDialog d, "change"): d.Change(Flag(0), Flag(1)); break;
            case (Game.RepairDialog d, "ok"): d.Accept(); break;
            case (Game.TaxDialog d, "set"): d.Set(Int(0)); break;
            case (Game.TaxDialog d, "ok"): d.Accept(); break;
            case (Game.BuildFleetDialog d, "change"): d.Change(Flag(0), Flag(1)); break;
            case (Game.BuildFleetDialog d, "ok"): d.Accept(); break;
            case (Game.RecruitsDialog d, "city"): d.ChooseCity(Line()); break;
            case (Game.RecruitsDialog d, "type"): d.ChooseType(Int(0)); break;
            case (Game.RecruitsDialog d, "change"): d.ChangeSize(Flag(0), Flag(1)); break;
            case (Game.RecruitsDialog d, "recruit"): d.RecruitUnit(); break;
            case (Game.RecruitsDialog d, "mobilise"): d.Mobilise(Chosen(0, 1)); break;
            case (Game.RecruitsDialog d, "disband"): d.Disband(Chosen(0, 1)); break;
            case (Game.RecruitsDialog d, "ok"): d.Accept(); break;
            case (Game.MercenariesDialog d, "choose"): d.Choose(Line()); break;
            case (Game.MercenariesDialog d, "recruit"): d.Recruit(); break;
            case (Game.MercenariesDialog d, "ok"): d.Accept(); break;
            case (Game.PoliticsDialog d, "propose"): d.Propose(Int(0), Int(1)); break;
            case (Game.PoliticsDialog d, "ok"): d.Accept(); break;
            case (Game.UnitsDialog d, "rename"): d.Rename(Chosen(0)); break;
            case (Game.UnitsDialog d, "split"): d.Split(Chosen(0)); break;
            case (Game.UnitsDialog d, "join"): d.Join(Chosen(0)); break;
            case (Game.UnitsDialog d, "disband"): d.Disband(Chosen(0)); break;
            case (Game.UnitsDialog d, "ok"): d.Accept(); break;
            case (Game.UnitsDialog { Child: null }, "child change" or "child ok" or "child cancel"): break;
            case (Game.UnitsDialog { Child: Game.SplitDialog c }, "child change"): c.Change(Flag(0), Flag(1)); break;
            case (Game.UnitsDialog { Child: Game.RenameDialog }, "child change"): break;
            case (Game.UnitsDialog { Child: Game.SplitDialog c }, "child ok"): c.Accept(); break;
            case (Game.UnitsDialog { Child: Game.RenameDialog c }, "child ok"): c.Accept(a[2].GetString()!); break;
            case (Game.UnitsDialog { Child: Dialog c }, "child cancel"): c.Cancel(); break;
            case (Game.ArmiesDialog d, "supplies"): d.ChangeSupplies(Flag(0), Flag(1)); break;
            case (Game.ArmiesDialog d, "money"): d.ChangeMoney(Flag(0), Flag(1)); break;
            case (Game.ArmiesDialog d, "transfer"): d.Transfer(Flag(0), Chosen(1, Flag(0) ? 0 : 1)); break;
            case (Game.ArmiesDialog d, "disband"): d.Disband(Flag(0), Chosen(1, Flag(0) ? 0 : 1)); break;
            case (Game.ArmiesDialog d, "ok"): d.Accept(); break;
            case (Game.FleetsDialog d, "ships"): d.ChangeShips(Flag(0), Flag(1)); break;
            case (Game.FleetsDialog d, "supplies"): d.ChangeSupplies(Flag(0), Flag(1)); break;
            case (Game.FleetsDialog d, "money"): d.ChangeMoney(Flag(0), Flag(1)); break;
            case (Game.FleetsDialog d, "ok"): d.Accept(); break;
            case (Game.SupplyDialog d, "provider"): d.ChooseProvider(Line()); break;
            case (Game.SupplyDialog d, "supplies"): d.ChangeSupplies(Flag(0), Flag(1)); break;
            case (Game.SupplyDialog, "buying" or "buy") when dialog.Numbers[7] < 0: break;      // hidden unless it deals with a city
            case (Game.SupplyDialog d, "buying"): d.ChangeBuying(Flag(0), Flag(1)); break;
            case (Game.SupplyDialog d, "buy"): d.Buy(); break;
            case (Game.SupplyDialog d, "money"): d.ChangeMoney(Flag(0), Flag(1)); break;
            case (Game.SupplyDialog d, "ok"): d.Accept(); break;
            case (_, "cancel"): dialog.Cancel(); break;
            default: throw new ArgumentException($"no button {button}");
        }
    }

    /// <summary>What there is to compare: the numbers, and while the dialog is open its figures and lists.</summary>
    public static object?[] Describe(Dialog? dialog)
    {
        if (dialog is null) return [null];
        if (dialog.Closed) return ["closed"];
        Dialog? child = (dialog as Game.UnitsDialog)?.Child is { Closed: false } c ? c : null;
        return
        [
            dialog.Numbers.ToArray(), dialog.Figures.Where(f => f != "").ToArray(), dialog.Lists.Select(list => list.ToArray()).ToArray(),
            child?.Numbers.ToArray(), child?.Figures.ToArray(),
        ];
    }
}
