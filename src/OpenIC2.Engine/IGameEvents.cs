namespace OpenIC2.Engine;

/// <summary>What the rules ask of the windows, sounds and players while they run.</summary>
public interface IGameEvents
{
    /// <summary>Plays one of the original's numbered sounds, original 0x45BF28.</summary>
    void PlaySound(int number);

    /// <summary>A nation comes back to life, original 0x45BE94.</summary>
    void NationEnabled(int nation);

    /// <summary>A nation has lost its last city, original 0x45BED4.</summary>
    void NationDisabled(int nation);

    /// <summary>The open windows are out of date, original 0x45BA6C.</summary>
    void RefreshWindows();

    /// <summary>
    /// A human player's leader is overthrown, original 0x45C238. The original asks the player here how to go on,
    /// and can end the turn from within; that part is not ported.
    /// </summary>
    void HumanLeaderFalls(int nation);
}

/// <summary>Ignores every request.</summary>
public sealed class NoGameEvents : IGameEvents
{
    public void PlaySound(int number) { }
    public void NationEnabled(int nation) { }
    public void NationDisabled(int nation) { }
    public void RefreshWindows() { }
    public void HumanLeaderFalls(int nation) { }
}
