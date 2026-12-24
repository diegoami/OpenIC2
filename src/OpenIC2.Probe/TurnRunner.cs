using System.Text.Json;
using OpenIC2.Engine;

/// <summary>Plays whole turns, as the harness asks.</summary>
sealed class TurnRunner(Game game, GameMemory m, EventLog log)
{
    /// <summary>A game that has gone astray and would perhaps never end.</summary>
    public sealed class TooLong : Exception;

    /// <summary>Gives one order and returns what the harness wants to see of it.</summary>
    public object? Do(JsonElement order)
    {
        log.Answer = true;
        switch (order[0].GetString())
        {
            case "computer turn": game.PlayComputerTurn(); break;
            case "play": game.Play(); break;
            case "end turn":
                IReadOnlyList<string> warnings = game.EndTurnWarnings();
                game.EndTurn();
                return warnings;
            case "abdicate": game.Abdicate(); break;
            case "battle": FinishBattle(order[1].GetBoolean()); break;
            default: throw new ArgumentException("unknown order");
        }
        return null;
    }

    /// <summary>The computer leads the players' armies to the end of the battle, and the game goes on.</summary>
    public void FinishBattle(bool peace)
    {
        Game.Battle battle = game.BattleMap();
        for (int i = 0; i < 4 && m.U8(Addresses.InBattle) != 0; i++) battle.LetComputerLead();
        Game.BattleOverDialog result = game.EndBattle();
        result.Accept();
        if (result.Next is Game.PeaceOfferDialog offer && peace) offer.Accept();
        if (result.Next is Game.SettlementDialog terms && peace) terms.Accept();
        if (m.U8(Nation.At(m.I16(Addresses.CurrentNation)) + Nation.Human) == 0) game.Play();
    }

    /// <summary>
    /// The state without what the port does not keep as the original does: where the information window goes during a battle,
    /// and what is left in the second half of a fleet's route when it has none.
    /// </summary>
    public static byte[] Comparable(GameMemory m)
    {
        var copy = new GameMemory();
        m.Image.CopyTo(copy.Image);
        for (int n = 0; n < Addresses.NationCount; n++) copy.At(Nation.At(n) + 0x47E, 8).Clear();
        for (int f = 0; f < 100; f++) if (copy.I16(Fleet.At(f) + Fleet.RouteX) == -1) copy.SetI16(Fleet.At(f) + Fleet.RouteX + 2, 0);
        return copy.Image.ToArray();
    }
}
