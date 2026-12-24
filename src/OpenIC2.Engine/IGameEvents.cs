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

    /// <summary>
    /// A battle with a human player on one side begins, original 0x45C178. The two armies are in
    /// <see cref="Addresses.BattleWords"/>.
    /// </summary>
    void StartBattle();

    /// <summary>
    /// Something on the battle map or in the information window has changed, and the player should have time to see it, in
    /// tenths of a second, original 0x448FFC.
    /// </summary>
    void Pause(int tenths);

    /// <summary>One side has made its moves in a battle; its attacks follow. The start of original 0x439C20.</summary>
    void BattleTurnEnds();

    /// <summary>
    /// The computer is moving a human player's army: true if the player has clicked to take over. The original looks for a
    /// waiting click on the information window.
    /// </summary>
    bool TakeOver();

    /// <summary>A battle is over, original 0x45C1C8. <see cref="Game.EndBattle"/> has the result.</summary>
    void BattleEnds();

    /// <summary>Tells the player why an order cannot be carried out, original 0x42D750.</summary>
    void Refuse(string message);

    /// <summary>Asks the player to confirm an order, original 0x42D750.</summary>
    bool Confirm(string question);
}

/// <summary>Ignores every request and confirms every order.</summary>
public sealed class NoGameEvents : IGameEvents
{
    public void PlaySound(int number) { }
    public void NationEnabled(int nation) { }
    public void NationDisabled(int nation) { }
    public void RefreshWindows() { }
    public void HumanLeaderFalls(int nation) { }
    public void StartBattle() { }
    public void Pause(int tenths) { }
    public void BattleTurnEnds() { }
    public bool TakeOver() => false;
    public void BattleEnds() { }
    public void Refuse(string message) { }
    public bool Confirm(string question) => true;
}
