namespace OpenIC2.Strategy;

/// <summary>
/// An experiment, after the behaviour "guard" of the other project (see the lab's issues 4 and 6): an army on an errand looks after itself first, and no army ends a siege where it would be caught.
/// </summary>
public sealed partial class Strategist
{
    /// <summary>Letters: r for armies that go round for mercenaries, f for armies on their way to a ferry, s for sieges, k to keep the errand if there is a safe square in reach.</summary>
    public string Guards { get; set; } = "";

    /// <summary>In danger, it leaves its errand for this turn: joins another army, goes to a safe square, fights if it is cornered and has a chance, or runs.</summary>
    private bool Interrupted(Stack army, char errand)
    {
        if (!Guards.Contains(errand) || !Threatened(army.Tile, army)) return false;
        var reach = Reach(army);
        var how = "joins";
        if (Guards.Contains('k') && army.Moves > 0 && reach.Any(step => !Threatened(step.Key, army)))
        {
            if (errand == 'r') return false;     // going round, it only stops on safe squares anyway
            var aside = reach.Where(step => !Threatened(step.Key, army)).OrderBy(step => step.Value).ThenBy(step => step.Key).First().Key;
            Go(army, aside);
            Supply(army);
            _reserved.Add(army.Id);
            Say($"  guard {errand}: {army.Id} ({army.Troops} men) steps aside");
            return true;
        }

        if (!JoinInDanger(army, reach))
        {
            if (army.Moves <= 0) return false;
            var safe = reach.Where(step => !Threatened(step.Key, army)).OrderBy(step => step.Value).ThenBy(step => step.Key).Select(step => step.Key).FirstOrDefault(-1);
            how = safe >= 0 ? "leaves" : "fights";
            if (safe >= 0)
            {
                Go(army, safe);
                Supply(army);
            }
            else if (!FightCornered(army, reach))
            {
                how = "runs";
                Flee(army, reach);
            }
        }

        _reserved.Add(army.Id);
        _recruiters.Remove(army.Id);
        _boarding.Remove(army.Id);
        _following.Remove(army.Id);
        Say($"  guard {errand}: {army.Id} ({army.Troops} men) {how}");
        return true;
    }

    /// <summary>Whether an enemy could catch the army on this square after the assault, which costs it 1 to 15% of its men and all its moves (0x44B27C).</summary>
    private bool CaughtAfterSiege(Stack army, CityFact town, int tile)
    {
        if (!Guards.Contains('s') || town.Id == _gather) return false;
        var left = 1 - (Math.Clamp(6.0 * town.Defence / Math.Max(1, army.Siege), 1, 15) / 100);
        var now = Roster(army);
        var after = now with { Units = [.. now.Units.Select(unit => unit with { Troops = (int)(unit.Troops * left) }).Where(unit => unit.Troops > 0)] };
        return _armies.Values.Any(foe => foe.Nation != Me && (foe.Nation == town.Owner || Hostile(foe.Nation)) && _map.Distance(tile, foe.Tile) <= settings.AvoidTiles
            && FocusForecast.Estimate(after, Roster(foe), false, UseFocusV3) is var odds && (odds.Win < 0.55 || odds.OwnRetained < 0.25));
    }
}
