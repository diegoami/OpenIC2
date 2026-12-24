namespace OpenIC2.Engine;

/// <summary>The Delphi runtime's random generator, with its seed kept in the game state.</summary>
public static class DelphiRandom
{
    /// <summary>Random(limit), original 0x40284C: a value from 0 to limit - 1.</summary>
    public static int Next(GameMemory m, int limit)
    {
        uint seed = unchecked(m.U32(Addresses.RandomSeed) * 0x08088405u + 1u);
        m.SetU32(Addresses.RandomSeed, seed);
        return (int)(((ulong)(uint)limit * seed) >> 32);
    }
}
