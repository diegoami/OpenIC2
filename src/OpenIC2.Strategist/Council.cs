namespace OpenIC2.Strategy;

/// <summary>
/// OpenIC2's own, an experiment: one place that weighs what the nation could do against what it costs in the situation at hand, instead of a limit for each rule. Everything is counted
/// in towns: what a choice brings or costs until it has done its work. Fleets, taxes and the defence of our own land come before it so far.
/// </summary>
public sealed partial class Strategist
{
    /// <summary>What the council decides, by letters: t for taxes, f for a fleet in advance, d for the defence of our own land.</summary>
    public string Council { get; set; } = "";

    // Seen in 144 games of large nations: a strong army takes about four towns in a hundred turns.
    private const double TownsAnArmyTurn = 0.04;

    private const int FleetTurns = 12, FleetPrice = 1_200;

    /// <summary>0 to 1: how short of money. With 8,000 to spare nothing better is left to buy.</summary>
    private double _need;

    /// <summary>0 to 1: how close to the unity at which disloyal towns go over with their neighbours.</summary>
    private double _danger;

    /// <summary>0 to 1: how much a turn counts. Nothing when the goal is out of reach or as good as reached.</summary>
    private double _haste;

    /// <summary>What a thousand talents are worth, in towns.</summary>
    private double Thousand => 0.15 + (1.5 * _need);

    private void Assess()
    {
        if (Council == "") return;
        _need = 1 - Unit(Spare / 8_000.0);
        _danger = Unit((950 - Unity) / 300.0);
        var left = Math.Max(1, 480 - _turn);
        var pace = (_cities.Count - _own.Nation.Cities) / (double)left;     // towns a turn that victory still asks for; a large nation gains about a third of one
        _haste = Unit(pace / 0.4) * Unit((1.6 - pace) / 0.8);
    }

    /// <summary>A fleet before anybody waits for it: worth the turns that the armies of a coast would stand idle while it is built.</summary>
    private (double Gain, double Cost) FleetInAdvance(Shore from, Dictionary<int, Shore> shores)
    {
        var beyond = shores.Values.Where(to => to.Id != from.Id && to.RivalTowns >= settings.SmallShore).Sum(to => to.RivalTowns);
        if (beyond < 8 || from.Stacks.Count == 0) return (0, 0);
        var work = Math.Max(0, from.RivalTowns - Math.Min(settings.Leftover, from.OwnTowns / 6)) / (from.Stacks.Count * TownsAnArmyTurn * 2);     // turns until this coast is done
        var idle = Math.Max(0, FleetTurns - work);
        var leaving = Math.Min(from.Stacks.Count, Math.Max(1, beyond / 5.0));
        var gain = idle * leaving * TownsAnArmyTurn * (0.5 + _haste) * (1 - (0.7 * _danger));     // whoever leaves does not defend
        return (gain, (FleetPrice + (FleetPrice / 4)) / 1_000.0 * Thousand);
    }

    /// <summary>High or low taxes, for one turn: the money against the loyalty that it costs where enemies are near.</summary>
    private (double Gain, double Cost) HighTaxes(List<CityFact> homes)
    {
        var more = _own.TaxBaseQuarterShare * 4 * 0.3;
        var foes = _armies.Values.Where(army => Hostile(army.Nation) && army.Troops >= 8_000).ToList();
        var waver = homes.Count(home => home.Loyalty < 65 && !home.Capital && foes.Any(foe => _map.Distance(foe.Tile, Tile(home)) <= 18));
        return (more / 1_000 * Thousand / 6, (_danger * waver / 15) + (0.1 * _danger));     // about 15 turns of low taxes make a town loyal again
    }

    /// <summary>Towns lost if this enemy storms the worst one near it: that one, and those that would go over, as far as unity is low.</summary>
    private double AtStake(Stack foe)
    {
        var siege = Roster(foe).Units.Sum(Breach) / 80.0 * 70;
        var weak = Homes.Where(home => _map.Distance(Tile(home), foe.Tile) <= 18 && home.Defence < siege).ToList();
        return weak.Where(home => _map.Distance(Tile(home), foe.Tile) <= 9)
            .Select(town => 1 + (_danger * weak.Count(other => other != town && !other.Capital && other.Loyalty < 65 && _map.Distance(Tile(other), Tile(town)) < 9)))
            .DefaultIfEmpty(0).Max();
    }

    private readonly Dictionary<string, double> _stakes = new(StringComparer.Ordinal);
    private int _stakesTurn = -1;

    /// <summary>What an army is worth as a target because of what it threatens. Late, when every turn counts, conquest comes first.</summary>
    private double DefenceWeight(Stack foe)
    {
        if (_stakesTurn != _turn)
        {
            _stakes.Clear();
            _stakesTurn = _turn;
        }

        if (!_stakes.TryGetValue(foe.Id, out var stake)) _stakes[foe.Id] = stake = AtStake(foe);
        return stake < 1.5 ? 0 : 12 * Math.Min(stake, 6) * (1 - (0.4 * _haste));
    }
}
