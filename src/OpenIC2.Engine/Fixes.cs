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

    All = 2047,
}

public sealed partial class Game
{
    /// <summary>The faults to correct. This can change at any time, and is not part of a saved game.</summary>
    public Fixes Fixes { get; set; }

    private bool Fixed(Fixes fix) => (Fixes & fix) != 0;

    private string Spelled(string text) => Fixed(Fixes.Spelling) ? text.Replace("conquerred", "conquered").Replace("suuplies", "supplies") : text;
}
