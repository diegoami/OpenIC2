using OpenIC2.Engine;

/// <summary>
/// Plays a battle that was recorded from the running original, and compares each save that was made on the way: one at the end
/// of every turn, before its attacks, and one after the battle. The computer led both armies.
/// </summary>
static class RecordedBattle
{
    /// <summary>The addresses that differ in each save, and the random generator's state at the same moments.</summary>
    public static (List<int[]> Differences, List<uint> Seeds) Play(
        GameMemory m, Game game, EventLog log, IReadOnlyList<string> turns, string? after)
    {
        List<int[]> differences = [];
        List<uint> seeds = [];
        void Compare(string file)
        {
            seeds.Add(m.U32(Addresses.RandomSeed));
            differences.Add(Differences(m, file));
        }

        log.OnTurnEnd = () =>
        {
            if (differences.Count == turns.Count) throw new TooManyTurns();
            Compare(turns[differences.Count]);
        };
        try
        {
            Fight(m, game, log, turns);
        }
        catch (TooManyTurns)
        {
            return (differences, seeds);
        }
        Game.BattleOverDialog result = game.EndBattle();
        result.Accept();
        seeds.Add(m.U32(Addresses.RandomSeed));
        if (after is not null) differences.Add(Differences(m, after));
        return (differences, seeds);
    }

    private sealed class TooManyTurns : Exception;

    private static void Fight(GameMemory m, Game game, EventLog log, IReadOnlyList<string> turns)
    {
        Game.Battle battle = game.BattleMap();
        if (m.U8(Addresses.InBattle) != 0) battle.Start();
        else
        {
            GameMemory first = Load(turns[0]);
            game.AttackArmy(first.I16(Addresses.BattleWords), first.I16(Addresses.BattleWords + 2));
            battle.Start();
        }
        // The recordings let the computer lead as soon as it was the player's turn, once for each human player.
        for (int i = 0; i < 2 && !log.Entries.Contains("battle ends"); i++) battle.LetComputerLead();
        if (!log.Entries.Contains("battle ends")) throw new InvalidDataException("The battle did not end.");
    }

    private static GameMemory Load(string file)
    {
        var m = new GameMemory();
        GameFiles.LoadGame(m, new MemoryStream(File.ReadAllBytes(file)));
        return m;
    }

    /// <summary>Saves a copy of the game, and compares it with a save as the loader sees them.</summary>
    private static int[] Differences(GameMemory m, string file)
    {
        GameMemory expected = Load(file), copy = new(), actual = new();
        m.Image.CopyTo(copy.At(GameMemory.Start, m.Image.Length));
        var saved = new MemoryStream();
        GameFiles.SaveGame(copy, saved, new(expected.I16(Addresses.WindowLeft), expected.I16(Addresses.WindowTop),
            expected.I16(Addresses.WindowHeight), expected.I16(Addresses.WindowWidth)));
        saved.Position = 0;
        GameFiles.LoadGame(actual, saved);
        return [.. Enumerable.Range(0, m.Image.Length).Where(i => actual.Image[i] != expected.Image[i]).Select(i => GameMemory.Start + i)];
    }
}
