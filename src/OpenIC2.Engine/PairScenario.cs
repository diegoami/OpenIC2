namespace OpenIC2.Engine;

/// <summary>A prepared alliance for two human players in the standard campaign.</summary>
public sealed record PairScenario(string Id, string Title, int First, int Second, uint Seed)
{
    public static IReadOnlyList<PairScenario> All { get; } = Array.AsReadOnly<PairScenario>(
    [
        new("dacia-thracia", "Dacia and Thracia", 10, 15, 165),
        new("galatia-bithynia", "Galatia and Bithynia", 12, 11, 165),
        new("illyria-greece", "Illyria and Greece", 9, 7, 157),
    ]);

    public void Prepare(GameMemory memory, Game game, bool jointAlliance = false)
    {
        game.SetLeaders([.. Enumerable.Range(0, Addresses.NationCount)
            .Select(nation => nation == First || nation == Second ? game.LeaderOf(nation) : null)]);
        if (StartingRelation(memory) != Relation.Alliance)
            game.SetRelation(First, Second, Relation.Alliance);
        if (!jointAlliance) return;
        memory.JointAlliance = this;
        game.ShareStartingWars(First, Second);
    }

    public short StartingRelation(GameMemory memory) =>
        memory.I16(Nation.At(First) + Nation.Relations + Second * 2);
}
