using OpenIC2.Engine;
using Xunit;

namespace OpenIC2.Tests;

public class JointAllianceTests
{
    private readonly GameMemory memory = new();
    private readonly Game game;
    private static readonly PairScenario Pair = PairScenario.All[0];
    private const int Enemy = 4;
    private const int OtherEnemy = 7;

    public JointAllianceTests()
    {
        game = new Game(memory, new NoGameEvents());
        for (int n = 0; n < Addresses.NationCount; n++)
        {
            memory.SetI16(Nation.At(n) + Nation.Unity, 500);
            memory.SetI16(Nation.At(n) + Nation.TaxBase, 400);
        }
    }

    private short RelationOf(int nation, int other) =>
        memory.I16(Nation.At(nation) + Nation.Relations + 2 * other);

    [Fact]
    public void The_pair_begin_with_each_others_enemies()
    {
        game.SetRelation(Pair.First, Pair.Second, Relation.Alliance);
        memory.SetI16(Nation.At(Pair.First) + Nation.Relations + 2 * Enemy, Relation.War);
        memory.SetI16(Nation.At(Enemy) + Nation.Relations + 2 * Pair.First, Relation.War);
        Pair.Prepare(memory, game, jointAlliance: true);
        Assert.Equal(Relation.War, RelationOf(Pair.Second, Enemy));
        Assert.Equal(Relation.Alliance, RelationOf(Pair.First, Pair.Second));
    }

    [Fact]
    public void New_wars_are_shared_even_when_the_enemy_declares_them()
    {
        Pair.Prepare(memory, game, jointAlliance: true);
        game.SetRelation(Pair.First, Enemy, Relation.War);
        game.SetRelation(OtherEnemy, Pair.Second, Relation.War);
        Assert.Equal(Relation.War, RelationOf(Enemy, Pair.Second));
        Assert.Equal(Relation.War, RelationOf(OtherEnemy, Pair.First));
    }

    [Fact]
    public void A_third_party_alliance_cannot_turn_the_pair_against_each_other()
    {
        Pair.Prepare(memory, game, jointAlliance: true);
        game.SetRelation(Pair.First, Enemy, Relation.Alliance);
        game.SetRelation(Pair.Second, Enemy, Relation.War);
        Assert.Equal(Relation.Alliance, RelationOf(Pair.First, Pair.Second));
        Assert.Equal(Relation.War, RelationOf(Pair.First, Enemy));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_separate_peace_keeps_the_pact_but_does_not_end_the_partners_war(bool harsh)
    {
        Pair.Prepare(memory, game, jointAlliance: true);
        game.SetRelation(Pair.First, Enemy, Relation.War);
        memory.SetI32(Nation.At(Pair.First) + Nation.Wealth, 100000);
        if (harsh) memory.SetI32(Nation.At(Enemy) + Nation.Wealth, 200000);
        game.MakePeace(Enemy, Pair.First);
        Assert.Equal(Relation.Alliance, RelationOf(Pair.Second, Pair.First));
        Assert.Equal(Relation.War, RelationOf(Pair.Second, Enemy));
        Assert.True(RelationOf(Pair.First, Enemy) < 0);
    }

    [Fact]
    public void A_player_cannot_leave_the_pact_while_both_seats_are_human()
    {
        Pair.Prepare(memory, game, jointAlliance: true);
        memory.SetI16(Addresses.CurrentNation, Pair.First);
        Game.PoliticsDialog politics = game.Politics();
        politics.Propose(Pair.Second, Relation.War);
        Assert.Equal(Relation.Alliance, politics.Numbers[Pair.Second]);
        politics.Propose(Pair.Second, Relation.Peace);
        politics.Accept();
        Assert.Equal(Relation.Alliance, RelationOf(Pair.First, Pair.Second));

        memory.SetU8(Nation.At(Pair.Second) + Nation.Human, 0);
        game.SetRelation(Pair.First, Pair.Second, Relation.War);
        Assert.Equal(Relation.War, RelationOf(Pair.First, Pair.Second));
    }

    [Fact]
    public void Rules_are_opt_in_and_the_selected_pair_survives_a_save()
    {
        Pair.Prepare(memory, game);
        game.SetRelation(Pair.First, Enemy, Relation.War);
        Assert.Equal(Relation.Peace, RelationOf(Pair.Second, Enemy));
        using var regular = new MemoryStream();
        GameFiles.SaveGame(memory, regular, default);

        Pair.Prepare(memory, game, jointAlliance: true);
        using var joint = new MemoryStream();
        GameFiles.SaveGame(memory, joint, default);
        joint.Position = 0;
        var loaded = new GameMemory();
        GameFiles.LoadGame(loaded, joint);
        Assert.Equal(Pair, loaded.JointAlliance);
        new Game(loaded, new NoGameEvents()).SetRelation(OtherEnemy, Pair.First, Relation.War);
        Assert.Equal(Relation.War, loaded.I16(Nation.At(Pair.Second) + Nation.Relations + 2 * OtherEnemy));

        regular.Position = 0;
        GameFiles.LoadGame(loaded, regular);
        Assert.Null(loaded.JointAlliance);
    }
}
