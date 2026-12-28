namespace OpenIC2.Strategy;

/// <summary>
/// OpenIC2's own, an experiment: how many towns an enemy army can cost before it has taken the first. When unity is low, disloyal towns near a stormed one go over with it.
/// </summary>
public sealed partial class Strategist
{
    /// <summary>What a town in danger weighs when an army chooses where to go. 0 for the usual rules only.</summary>
    public int DefendWeight { get; set; }

    /// <summary>So many towns must be in danger from one enemy army.</summary>
    public int DefendTowns { get; set; } = 2;

    /// <summary>Unity up to which towns are taken to go over with a neighbour. The rule says below 650, but several towns may fall in one round, and a player sees unity only in steps.</summary>
    private const int Shaky = 750;

    private readonly Dictionary<string, int> _menace = new(StringComparer.Ordinal);
    private int _menaceTurn = -1;

    /// <summary>Towns that fall if this army storms the worst one near it.</summary>
    private int Menace(Stack foe)
    {
        if (_menaceTurn != _turn)
        {
            _menace.Clear();
            _menaceTurn = _turn;
        }

        if (_menace.TryGetValue(foe.Id, out var known)) return known;
        var siege = Roster(foe).Units.Sum(Breach) / 80.0 * 70;
        var weak = Homes.Where(home => _map.Distance(Tile(home), foe.Tile) <= 18 && home.Defence < siege).ToList();
        var worst = weak.Where(home => _map.Distance(Tile(home), foe.Tile) <= 9)
            .Select(town => 1 + (Unity > Shaky ? 0 : weak.Count(other => other != town && !other.Capital && other.Loyalty < 65 && _map.Distance(Tile(other), Tile(town)) < 9)))
            .DefaultIfEmpty(0).Max();
        return _menace[foe.Id] = worst;
    }

    private bool Menacing(Stack foe) => Council.Contains('d') ? DefenceWeight(foe) > 0 : DefendWeight > 0 && Menace(foe) >= DefendTowns;
}
