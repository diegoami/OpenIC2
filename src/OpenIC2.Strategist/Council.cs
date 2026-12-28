namespace OpenIC2.Strategy;

/// <summary>
/// OpenIC2's own: one place that weighs what the nation could do against what it costs in the situation at hand, instead of a limit for each rule. Everything is counted
/// in towns: what a choice brings or costs until it has done its work. Fleets, taxes and the defence of our own land come before it so far. See docs/council.md.
/// </summary>
public sealed partial class Strategist
{
    /// <summary>Whether the council decides. Only a trial goes without it.</summary>
    public bool Council { get; set; } = true;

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
        if (!Council) return;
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
        if (!Council) return 0;
        if (_stakesTurn != _turn)
        {
            _stakes.Clear();
            _stakesTurn = _turn;
        }

        if (!_stakes.TryGetValue(foe.Id, out var stake)) _stakes[foe.Id] = stake = AtStake(foe);
        return stake < 1.5 ? 0 : 12 * Math.Min(stake, 6) * (1 - (0.4 * _haste));
    }

    /// <summary>Orders a fleet before anybody needs it, at the port nearest to where most of our stacks stand, if it is worth its price now.</summary>
    private void OrderFleetInAdvance()
    {
        if (!Council || _turn >= 440 || Spare < FleetPrice) return;
        var taken = _routes.Concat(_missions.Select(mission => mission.Route).OfType<Route>()).Select(route => route.Fleet).ToHashSet();
        if (_fleets.Values.Any(fleet => !taken.Contains(fleet.Id) && fleet.Ships >= 60)) return;     // one is ready, or being built
        var shores = Shores();
        var from = shores.Values.Where(shore => shore.Stacks.Count >= 2).OrderByDescending(shore => shore.Stacks.Count).ThenBy(shore => shore.Id).FirstOrDefault();
        if (from is null) return;
        var (gain, cost) = FleetInAdvance(from, shores);
        if (gain <= cost) return;
        Say($"  council: a fleet in advance, worth {gain:F2} towns against {cost:F2}; {from.Stacks.Count} armies, {from.RivalTowns} rival towns left here; need of money {_need:F2}, danger {_danger:F2}, haste {_haste:F2}");
        foreach (var home in Homes.Where(home => _map.Shores(Tile(home)).Contains(from.Id) && _map.Near(Tile(home)).Any(_map.IsSea))
            .OrderBy(home => from.Stacks.Sum(stack => _map.Distance(stack.Tile, Tile(home)))).ThenBy(home => home.Id, StringComparer.Ordinal).Take(4).ToList())
        {
            if (!Order("order-fleet", ("city_id", home.Id), ("ships", 100), ("new_fleet_id", "f" + NewName()))) continue;
            _money -= FleetPrice;
            ReadFleets();
            Say($"  100 ships in advance at {home.Id}");
            return;
        }
    }

    /// <summary>Whether the council decides which mercenaries are paid ahead, instead of all or none by the nation. For a trial.</summary>
    public bool CouncilPays { get; set; }

    /// <summary>
    /// An army gets money only beside a town, and what is not in its purse at the end of the quarter makes its mercenaries leave. So at every visit it gets their pay for the quarter, if
    /// they are worth it: the part of the army that they are, for the time until others would have taken their place. A nation at the end of its credit pays only for what it cannot spare.
    /// </summary>
    private void PayAhead()
    {
        const int Turns = 18;       // the quarter, and two more until as many are hired, led to the front and fit
        _money = Status().You.Treasury;
        var visits = new List<(Stack Army, int Missing, double Gain)>();
        foreach (var army in Mine)
        {
            if (!_map.Near(army.Tile).Any(tile => _townAt.TryGetValue(tile, out var town) && !Hostile(town.Owner))) continue;
            var units = Roster(army).Units;
            var due = units.Where(unit => unit.Mercenary).Sum(unit => unit.Troops / 200 * Kinds[unit.UnitTypeId].Pay * unit.Quality / 5);
            var missing = Math.Min(1000, due + 20) - army.Money;
            if (due == 0 || missing <= 0) continue;
            double Worth(UnitView unit) => Fighting(unit) + (Breach(unit) / 10_500.0);
            var share = units.Where(unit => unit.Mercenary).Sum(Worth) / units.Sum(Worth);
            visits.Add((army, missing, share * Math.Clamp(army.Siege / 20_000.0, 0.15, 1) * TownsAnArmyTurn * Turns));
        }

        foreach (var (army, missing, gain) in visits.OrderByDescending(visit => visit.Gain / visit.Missing).ThenBy(visit => visit.Army.Id, StringComparer.Ordinal))
        {
            var beyond = Math.Max(0, missing - Spare);     // what goes beyond the credit line brings the leader's fall nearer
            var cost = (missing / 1_000.0 * Thousand) + (beyond / 1_000.0 * 5);
            if (gain <= cost)
            {
                Say($"  council: no pay ahead for {army.Id}, worth {gain:F2} towns against {cost:F2} for {missing} talents; need of money {_need:F2}");
                continue;
            }

            if (Order("transfer-money", ("unit_id", army.Id), ("amount", missing))) _money -= missing;
        }
    }
}
