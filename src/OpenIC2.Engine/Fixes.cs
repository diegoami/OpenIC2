namespace OpenIC2.Engine;

/// <summary>
/// Faults of the original that a player can have corrected. None is by default: the port then plays as the original does. What each one changes is in docs/m7.md.
/// </summary>
[Flags]
public enum Fixes
{
    None = 0,

    /// <summary>Two players who settle after a battle also end their war, on the terms they have read.</summary>
    Settlement = 1,

    /// <summary>After relations are broken off, resentment fades equally fast between all nations.</summary>
    Resentment = 2,

    /// <summary>A unit recruited a moment ago can be mobilised or disbanded without hitting another one.</summary>
    Recruits = 4,

    /// <summary>A fleet in need of repair is reason enough for a warning at the end of a turn.</summary>
    FleetWarning = 8,

    /// <summary>The computer stops shooting when it has no shots left.</summary>
    Shots = 16,

    /// <summary>The computer only hires mercenaries its army can pay, and only repairs fleets its treasury can pay for.</summary>
    Spending = 32,

    /// <summary>The computer never places two units on one square.</summary>
    Placement = 64,

    /// <summary>The computer, and the warning at the end of a turn, recognise armies short of supplies.</summary>
    Hunger = 128,

    /// <summary>Three decisions of the computer no longer depend on what is left in memory.</summary>
    Leftovers = 256,

    /// <summary>Spelling mistakes.</summary>
    Spelling = 512,

    /// <summary>A nation that still has cities cannot rise again as if it had fallen, however low its unity.</summary>
    Revival = 1024,

    /// <summary>An army or fleet too weak to have any strength does not end the game with a division by zero, and one that has lost every man leaves the map.</summary>
    Weakness = 2048,

    /// <summary>An army lost at sea is struck from the fleet that carried it, not from the first fleet on the same square.</summary>
    Cargo = 4096,

    /// <summary>The news names the conquered nation, including when its last town defects.</summary>
    ConquestNews = 8192,

    All = 16383,
}

public sealed partial class Game
{
    /// <summary>The faults to correct. This can change at any time, and is not part of a saved game.</summary>
    public Fixes Fixes { get; set; }

    private bool Fixed(Fixes fix) => (Fixes & fix) != 0;

    /// <summary>A strength to divide by. The original divides by zero if there is none; with the fix it counts as a hundredth of the other side's, at least 1.</summary>
    private int Divisor(int strength, int other = 0) => strength == 0 && Fixed(Fixes.Weakness) ? Math.Max(1, other / 100) : strength;

    private string Spelled(string text) => Fixed(Fixes.Spelling) ? text.Replace("conquerred", "conquered").Replace("suuplies", "supplies") : text;
}
