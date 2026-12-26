namespace OpenIC2.Strategy;

/// <summary>
/// How careful to be, from 0 to 1. The other project had two fixed manners, standard and conservative; here they are the ends of a range, and the
/// strategist judges anew every turn where in it to play. The more careful, the less it borrows, the sooner it holds what it has when unity
/// falls, and the better the odds must be for a battle.
/// </summary>
public sealed partial class Strategist
{
    private readonly double? _fixed = settings.Caution;

    /// <summary>What was decided for this turn.</summary>
    public double Caution { get; private set; } = settings.Caution ?? 0;

    private int HoldUnity => settings.HoldUnity + (int)Math.Round(settings.CarefulUnity * Caution);

    private double Credit => settings.Credit - (settings.CarefulCredit * Caution);

    /// <summary>How far the odds asked for in a battle move towards those for an army that must not be lost.</summary>
    private double Guard => _fixed is null ? Caution : _own.Nation.Cities < 40 ? Caution : 0;

    private void Judge()
    {
        if (_fixed is not null)
        {
            return;
        }

        var homes = Homes.Select(Tile).ToList();
        double mine = Mine.Sum(army => (double)army.Field);
        // Enemy armies count in full beside our towns and not at all from 24 tiles away.
        var near = homes.Count == 0 ? 0 : _armies.Values.Where(other => Hostile(other.Nation))
            .Sum(other => other.Field * Math.Clamp((24 - homes.Min(home => _map.Distance(home, other.Tile))) / 16.0, 0, 1));
        var danger = Math.Clamp(((near / Math.Max(1, mine)) - 0.5) / 1.5, 0, 1);
        var small = Math.Clamp((40 - homes.Count) / 30.0, 0, 1);
        var losing = Math.Clamp(_raids.Count / Math.Max(3, homes.Count * 0.1), 0, 1);
        // Who is careful to the end runs out of time.
        var time = Math.Clamp((450 - _turn) / 90.0, 0, 1);
        var now = Math.Clamp((settings.CautionSmall * small) + (settings.CautionDanger * danger) + (settings.CautionLosing * losing), 0, 1) * time;
        Caution = _turn == 0 ? now : (Caution + now) / 2;
        if (_turn % 6 == 0)
        {
            Say($"  caution {Caution:0.00}: small {small:0.00}, enemies near {danger:0.00}, towns lost {losing:0.00}, time {time:0.00}");
        }
    }
}
