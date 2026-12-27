namespace OpenIC2.Strategy;

/// <summary>
/// OpenIC2's own: how much a nation can owe without falling. The limit is a share of its wealth, so every town it loses lowers it, and a leader whose debt is then above it falls at
/// once, whether a bill is due or not.
/// </summary>
public sealed partial class Strategist
{
    /// <summary>What a town adds to the debt limit for each thousand people: 3,000 of wealth, of which one part in 500 can be owed.</summary>
    private const int CreditPerThousand = 6;

    private const int LargestDebt = 20_000;

    /// <summary>So many of the largest towns may be lost at once without the debt being too high. An experiment.</summary>
    public int ReserveTowns { get; set; }

    /// <summary>Dismisses battalions as soon as the debt eats into that reserve and grows, not only before a bill that cannot be paid. An experiment.</summary>
    public bool DismissEarly { get; set; }

    /// <summary>Judges the need for a high tax by the income without it. An experiment.</summary>
    public bool SteadyTax { get; set; }

    /// <summary>The debt limit after such a loss.</summary>
    private int SafeLimit()
    {
        if (ReserveTowns == 0) return _debtLimit;
        var homes = Homes.Select(home => home.People * CreditPerThousand).OrderDescending().ToList();
        // The reports stop at the largest debt anyone may have; what a larger nation is worth beyond that is in its towns.
        var whole = _debtLimit < LargestDebt ? _debtLimit : Math.Max(LargestDebt, homes.Sum());
        return Math.Clamp(whole - homes.Take(ReserveTowns).Sum(), 0, _debtLimit);
    }
}
