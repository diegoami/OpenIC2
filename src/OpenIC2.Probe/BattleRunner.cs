using System.Text.Json;
using OpenIC2.Engine;

/// <summary>Plays a battle and the dialogs after it, as the harness asks.</summary>
sealed class BattleRunner(Game game)
{
    private readonly Game.Battle battle = game.BattleMap();
    private Dialog? dialog;

    /// <summary>Gives one order and returns what is on show afterwards.</summary>
    public object?[] Do(JsonElement order)
    {
        int Int(int i) => order[i].GetInt32();
        bool Flag(int i) => order[i].GetInt32() != 0;
        switch (order[0].GetString())
        {
            case "start": battle.Start(); break;
            case "click": battle.Click(Int(1), Int(2), Flag(3)); break;
            case "end": battle.EndTurn(); break;
            case "lead": battle.LetComputerLead(); break;
            case "surrender": battle.Surrender(); break;
            case "own units": battle.ShowOwnUnits(); break;
            case "enemy units": battle.ShowEnemyUnits(); break;
            case "moves": battle.ShowMoves(); break;
            case "pauses": dialog = game.BattlePauses(); break;
            case "pauses change": ((Game.PausesDialog)dialog!).Change(Flag(1), Flag(2), Flag(3)); break;
            case "pauses ok": ((Game.PausesDialog)dialog!).Accept(); break;
            case "result": dialog = game.EndBattle(); break;
            case "result ok":
                var result = (Game.BattleOverDialog)dialog!;
                result.Accept();
                dialog = result.Next;
                break;
            case "terms change": ((Game.SettlementDialog)dialog!).Change(Flag(1), Flag(2)); break;
            case "terms ok" when dialog is Game.SettlementDialog terms: terms.Accept(); break;
            case "terms ok": ((Game.PeaceOfferDialog)dialog!).Accept(); break;
            case "cancel": dialog!.Cancel(); break;
            default: throw new ArgumentException("unknown order");
        }
        return dialog is null or { Closed: true } ? [battle.Title, null, null]
            : [battle.Title, dialog.GetType().Name, dialog.Figures.Where(f => f != "").ToArray()];
    }
}
