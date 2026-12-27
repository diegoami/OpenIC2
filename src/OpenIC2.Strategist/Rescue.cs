namespace OpenIC2.Strategy;

/// <summary>
/// OpenIC2's own: an army in danger does something about it. It joins another, leaves, or fights; it does not wait to be caught. See docs/rescue.md.
/// </summary>
public sealed partial class Strategist
{
    /// <summary>In danger: goes beside the largest army in reach that has room, and becomes one with it.</summary>
    private bool JoinInDanger(Stack army, Dictionary<int, int> reach)
    {
        if (!Threatened(army.Tile, army)) return false;
        foreach (var mate in Mine.Where(a => a != army && a.Units + army.Units <= 20 && a.Troops + army.Troops <= settings.StackMen)
            .OrderByDescending(a => a.Field).ThenBy(a => a.Id, StringComparer.Ordinal).ToList())
        {
            var step = reach.Where(s => _map.Distance(s.Key, mate.Tile) == 1).OrderBy(s => s.Value).ThenBy(s => s.Key).Select(s => (int?)s.Key).FirstOrDefault();
            if (step is null) continue;
            // Two weak armies in the same danger are only worth joining if the larger one then has a chance.
            if (mate.Field < army.Field && !_recruiters.Contains(army.Id) && Threatened(mate.Tile, mate)) continue;
            Go(army, step.Value);
            if (!Order("join-armies", ("army_id", mate.Id), ("absorbed_army_id", army.Id))) continue;
            Say($"  {army.Id} ({army.Troops} men) in danger joins {mate.Id} ({mate.Troops} men)");
            ReadArmies();
            _recruiters.Remove(army.Id);
            return true;
        }

        return false;
    }

    /// <summary>In danger with no safe square in reach: attacks the enemy it has the best chance against, if that is a real one.</summary>
    private bool FightCornered(Stack army, Dictionary<int, int> reach)
    {
        var foes = _armies.Values.Where(a => Hostile(a.Nation)).Select(a => (Foe: a, Odds: Forecast(army, a, true))).Where(f => f.Odds.Win >= 0.4)
            .OrderByDescending(f => f.Odds.Win).ThenBy(f => f.Foe.Id, StringComparer.Ordinal).ToList();
        foreach (var (foe, odds) in foes)
        {
            var step = reach.Where(s => _map.Distance(s.Key, foe.Tile) == 1 && s.Value < army.Moves).OrderBy(s => s.Value).ThenBy(s => s.Key).Select(s => (int?)s.Key).FirstOrDefault();
            if (step is null) continue;
            Go(army, step.Value);
            if (!Order("attack-army", ("army_id", army.Id), ("target_army_id", foe.Id))) return false;
            ReadArmies();
            ReadCities();
            ReadNations();
            Say($"  {army.Id} (field {army.Field}) cornered, fought {foe.Id} of {foe.Nation} ({foe.Field}), chance {odds.Win:F2}: {(_armies.ContainsKey(foe.Id) ? "it stands" : "destroyed")}");
            return true;
        }

        return false;
    }
}
