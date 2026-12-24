using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

public sealed partial class Game
{
    /// <summary>Longest leader's name, in letters.</summary>
    public const int LongestLeaderName = 25;

    public string NationNameOf(int nation) => TextAt(Nation.At(nation));

    public string CityNameOf(int city) => TextAt(City.At(city));

    /// <summary>The current nation's player goes to lead another one, the first step of original 0x45B198.</summary>
    public void LeaveNation() => HandToComputer(m.I16(CurrentNation));

    public string LeaderOf(int nation) => TextAt(Nation.At(nation) + Nation.Leader);

    /// <summary>
    /// Says who leads the nations, original 0x457404: a name for each that a player leads, null for the computer. Who changes hands starts
    /// without debts and with a minimum of unity. A player who already leads a nation keeps the old name.
    /// </summary>
    public void SetLeaders(IReadOnlyList<string?> players)
    {
        for (int i = 0; i < NationCount; i++)
        {
            int n = Nation.At(i);
            bool human = m.U8(n + Nation.Human) != 0;
            if (human == players[i] is not null) continue;
            if (human)
            {
                m.SetU8(n + Nation.Human, 0);
                CopyString(LeaderName(i, Random(LeaderNamesPerNation)), n + Nation.Leader);
            }
            if (m.I32(n + Nation.Treasury) < 0) m.SetI32(n + Nation.Treasury, 0);
            m.SetI16(n + Nation.Unity, Math.Max((short)(human ? 500 : 450), m.I16(n + Nation.Unity)));
            if (human) continue;
            m.SetU8(n + Nation.Human, 1);
            byte[] name = System.Text.Encoding.Latin1.GetBytes(players[i]!);
            int length = Math.Min(name.Length, LongestLeaderName);
            name.AsSpan(0, length).CopyTo(m.At(n + Nation.Leader, length));
            m.SetU8(n + Nation.Leader + length, 0);
            int capital = City.At(m.I16(n + Nation.Capital));
            m.SetI16(n + Nation.MapY, m.I16(capital + City.Y) - 4);
            m.SetI16(n + Nation.MapX, m.I16(capital + City.X) - 4);
        }
    }
}
