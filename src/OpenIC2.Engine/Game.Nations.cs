using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

public sealed partial class Game
{
    /// <summary>
    /// Sets the relation between two nations, original 0x449B40. Peace after anything else first means a pause.
    /// An alliance brings the ally's wars, and a war brings war with the enemy's allies.
    /// </summary>
    public void SetRelation(int nation, int other, short relation)
    {
        int RelationAt(int a, int b) => Nation.At(a) + Nation.Relations + b * 2;

        if (relation == Relation.Peace)
            relation = m.I16(RelationAt(nation, other)) switch
            {
                Relation.Trade => -8,
                Relation.Alliance => -24,
                Relation.War => -18,
                _ => 0,
            };
        m.SetI16(RelationAt(nation, other), relation);
        m.SetI16(RelationAt(other, nation), relation);
        if (relation is not (Relation.Alliance or Relation.War)) return;

        AnnounceRelation(nation, other, relation);
        int drawnIn = relation == Relation.Alliance ? Relation.War : Relation.Alliance;
        for (int third = 0; third < NationCount; third++)
        {
            if (m.I16(RelationAt(other, third)) != drawnIn || m.I16(RelationAt(nation, third)) == Relation.War) continue;
            m.SetI16(RelationAt(nation, third), Relation.War);
            m.SetI16(RelationAt(third, nation), Relation.War);
            AnnounceRelation(nation, third, Relation.War);
        }
    }

    /// <summary>Original 0x449A44. News of a war that touches a human player is in capitals.</summary>
    private void AnnounceRelation(int nation, int other, int relation)
    {
        byte[] line =
        [
            .. NationName(nation), .. Text(relation == Relation.War ? " declares war on " : " forms an alliance with "),
            .. NationName(other), .. Text("."),
        ];
        bool human = m.U8(Nation.At(nation) + Nation.Human) != 0 || m.U8(Nation.At(other) + Nation.Human) != 0;
        if (relation == Relation.War && human)
            for (int i = 0; i < line.Length; i++) if (line[i] is >= (byte)'a' and <= (byte)'z') line[i] -= 32;
        AddNews(line);
    }

    /// <summary>A nation replaces its leader, original 0x44C8F0.</summary>
    private void DeposeLeader(int nation)
    {
        int n = Nation.At(nation);
        if (m.U8(n + Nation.Human) == 0)
            AddNews(NationName(nation), Text(" depose their leader "), StringAt(n + Nation.Leader), Text("."));
        else
        {
            m.SetI16(FallenLeader, nation);
            events.HumanLeaderFalls(nation);
        }

        int name;
        do name = LeaderName(nation, Random(LeaderNamesPerNation));
        while (CompareStrings(name, n + Nation.Leader) == 0);
        CopyString(name, n + Nation.Leader);

        short unity = m.I16(n + Nation.Unity);
        m.SetI16(n + Nation.Unity, Math.Max(unity, Math.Min((short)550, (short)(unity + 150))));
        if (m.I32(n + Nation.Treasury) < 0) m.SetI32(n + Nation.Treasury, 0);
        else Add32(n + Nation.Treasury, 1000);
        for (int other = 0; other < NationCount; other++)
            if (m.I16(n + Nation.Relations + other * 2) is > -6 and < 0) SetRelation(nation, other, Relation.Peace);
    }

    private static int LeaderName(int nation, int name) => LeaderNames + (nation * LeaderNamesPerNation + name) * LeaderNameBytes;

    /// <summary>The part shared by 0x44BED8 and 0x44BB18: recruits of a city that is lost disappear.</summary>
    private void RemoveRecruitsOf(int nation, int c)
    {
        for (int i = Nation.RecruitCount - 1; i >= 0; i--)
        {
            int recruit = Nation.RecruitAt(nation, i);
            if (m.I16(recruit + Recruit.Troops) > 0 && m.I16(recruit + Recruit.City) == c) RemoveRecruit(nation, i);
        }
    }

    /// <summary>Takes one entry out of the recruitment queue, original 0x44A610.</summary>
    private void RemoveRecruit(int nation, int slot)
    {
        for (int i = slot; i < Nation.RecruitCount - 1; i++)
            m.Copy(Nation.RecruitAt(nation, i + 1), Nation.RecruitAt(nation, i), Nation.RecruitBytes);
        // The original clears a word just past the last entry's start: the troops of the last entry.
        m.SetI16(Nation.RecruitAt(nation, Nation.RecruitCount - 1) + Recruit.Troops, 0);
    }
}
