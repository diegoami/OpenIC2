using System.Text.Json.Nodes;

namespace OpenIC2.Strategy;

/// <summary>
/// OpenIC2's own, an experiment: an army with too many archers is a weak one, also when no enemy is near. It meets an army with other troops and joins it, or both exchange battalions
/// until they have about the same share of archers.
/// </summary>
public sealed partial class Strategist
{
    /// <summary>The share of archers among its battalions, in a hundred, above which an army looks for others. 0 for never.</summary>
    public int TooManyArchers { get; set; }

    private static double Bows(IReadOnlyList<UnitView> units) => units.Count(u => u.UnitTypeId == "archers") / (double)Math.Max(1, units.Count);

    private bool Unmixed(Stack army) => army.Units >= 5 && Bows(Roster(army).Units) * 100 > TooManyArchers;

    /// <summary>Goes beside an army in reach that has other troops to give.</summary>
    private bool Remix(Stack army, Dictionary<int, int> reach)
    {
        if (TooManyArchers == 0 || !Unmixed(army) || _recruiters.Contains(army.Id)) return false;
        foreach (var mate in Mine.Where(a => a != army && a.Units >= 5 && !_recruiters.Contains(a.Id) && !_reserved.Contains(a.Id) && Bows(Roster(a).Units) * 100 <= TooManyArchers - 15)
            .OrderBy(a => _map.Distance(a.Tile, army.Tile)).ThenBy(a => a.Id, StringComparer.Ordinal).ToList())
        {
            var step = reach.Where(s => _map.Distance(s.Key, mate.Tile) == 1 && !Threatened(s.Key, army)).OrderBy(s => s.Value).ThenBy(s => s.Key).Select(s => (int?)s.Key).FirstOrDefault();
            if (step is null) continue;
            var joins = army.Units + mate.Units <= 20 && army.Troops + mate.Troops <= settings.StackMen;
            if (!joins && Swaps(Roster(army).Units, Roster(mate).Units).Length == 0) continue;
            Go(army, step.Value);
            if (joins ? Order("join-armies", ("army_id", mate.Id), ("absorbed_army_id", army.Id)) : Swap(army, mate))
            {
                Say($"  {army.Id} ({army.Units} battalions, too many archers) {(joins ? "joins" : "exchanges with")} {mate.Id}");
                ReadArmies();
                return true;
            }

            return false;
        }

        return false;
    }

    private bool Swap(Stack archers, Stack others) => Order("army-transfer", ("army_id", archers.Id), ("partner_army_id", others.Id),
        ("unit_steps", new JsonArray([.. Swaps(Roster(archers).Units, Roster(others).Units).Select(s => (JsonNode)s)])));

    /// <summary>One battalion of archers for one of the best others at a time. The game allows no army more than 20 battalions and 100,000 men on the way.</summary>
    private static string[] Swaps(IReadOnlyList<UnitView> a, IReadOnlyList<UnitView> b)
    {
        int bowsA = a.Count(u => u.UnitTypeId == "archers"), bowsB = b.Count(u => u.UnitTypeId == "archers");
        var count = (int)Math.Round((bowsA * b.Count - bowsB * a.Count) / (double)(a.Count + b.Count));
        var give = a.Select((u, i) => (u, i)).Where(x => x.u.UnitTypeId == "archers").OrderByDescending(x => x.u.Troops).ToList();
        var take = b.Select((u, i) => (u, i)).Where(x => x.u.UnitTypeId != "archers").OrderByDescending(x => Fighting(x.u)).Skip(1).ToList();     // it keeps its best
        int menA = a.Sum(u => u.Troops), menB = b.Sum(u => u.Troops);
        var steps = new List<string>();
        for (var i = 0; i < Math.Min(count, Math.Min(give.Count, take.Count)); i++)
        {
            int from = give[i].u.Troops, to = take[i].u.Troops;
            string gives = $"a{give[i].i}:b", takes = $"b{take[i].i}:a";
            if (menA - from + to > 100_000 || menB - to + from > 100_000) break;
            if (b.Count < 20 && menB + from <= 100_000) steps.AddRange([gives, takes]);
            else if (a.Count < 20 && menA + to <= 100_000) steps.AddRange([takes, gives]);
            else break;
            menA += to - from;
            menB += from - to;
        }

        return [.. steps];
    }
}
