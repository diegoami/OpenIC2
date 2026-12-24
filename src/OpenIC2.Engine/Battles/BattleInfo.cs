using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

public sealed partial class Game
{
    /// <summary>What the information window says during a battle. The original keeps its lines in the game's memory.</summary>
    public sealed partial class Battle
    {
        /// <summary>The lines on show.</summary>
        public IReadOnlyList<string> Information =>
            [.. Enumerable.Range(0, m.I16(LastInfoLine) + 1).Select(i => game.TextAt(InfoLines + i * NewsBytes))];

        private void Info(int line, string text) => game.SetText(InfoLines + line * NewsBytes, text);

        private string LongTypeName(int u) => game.TextAt(UnitType.At(Get(u, BattleUnit.Type)) + UnitType.LongName);

        private string ShortTypeName(int u) => game.UnitTypeName(Get(u, BattleUnit.Type));

        private string UnitName(int u) => game.TextAt(BattleUnit.At(u) + BattleUnit.Name);

        private string NameAndOrigin(int u) => UnitName(u) + (Get(u, BattleUnit.Label) > 0 ? " mercenaries" : "");

        private string MoraleName(int u) => game.TextAt(MoraleNames + (Get(u, BattleUnit.Morale) - 27) / 8 * 11);

        /// <summary>A number in a field of thirteen places, original 0x448E74.</summary>
        private static string Column(int value) => Padded(value).PadRight(13);

        private void DescribeUnit(int line, int u)
        {
            Info(line, NameAndOrigin(u));
            Info(line + 1, LongTypeName(u));
            Info(line + 2, "Troops" + Column(Get(u, BattleUnit.Troops)));
        }

        /// <summary>One unit, with more detail for its own side, original 0x438504.</summary>
        private void ShowUnit(int u)
        {
            int nation = NationOf(u < SideUnits ? 0 : 1), target = Get(u, BattleUnit.Target);
            Info(0, game.TextAt(Nation.At(nation)) + "'s army");
            Info(1, NameAndOrigin(u));
            Info(2, LongTypeName(u));
            Info(3, "Troops -" + Column(Get(u, BattleUnit.Troops))[3..]);
            int last = 3;
            if (nation == m.I16(BattleNation))
            {
                Info(4, "Quality -" + game.Grade(Get(u, BattleUnit.Quality)));
                Info(5, "Morale -" + MoraleName(u));
                Info(6, $"Moves -{Get(u, BattleUnit.Moves)}");
                Info(7, $"Shots -{Get(u, BattleUnit.Shots)}");
                last = 7;
                if (target > -1)
                {
                    Info(8, " ");
                    Info(9, "Unit set to attack");
                    DescribeUnit(10, target);
                    last = 12;
                }
            }
            m.SetI16(LastInfoLine, last);
        }

        /// <summary>Original 0x437724.</summary>
        public void ShowOwnUnits()
        {
            Info(0, game.TextAt(Nation.At(m.I16(BattleNation))) + "'s units");
            int line = 0;
            foreach (int u in Own.Where(Alive))
                Info(++line, $"{UnitName(u)} {(Get(u, BattleUnit.Label) < 1 ? "   " : ShortTypeName(u) + "    ")}{Money(Get(u, BattleUnit.Troops))}"
                    + $"    Q {game.Grade(Get(u, BattleUnit.Quality))}  M {MoraleName(u)}");
            m.SetI16(LastInfoLine, line);
        }

        /// <summary>Original 0x4378F8.</summary>
        public void ShowEnemyUnits()
        {
            Info(0, game.TextAt(Nation.At(NationOf(m.I16(BattleSide) == 0 ? 1 : 0))) + "'s units");
            int line = 0;
            foreach (int u in Enemies.Where(Alive))
                Info(++line, $"{UnitName(u)}   {(Get(u, BattleUnit.Label) > 0 ? "mercenaries   " : "")}{LongTypeName(u)}{Padded(Get(u, BattleUnit.Troops))}");
            m.SetI16(LastInfoLine, line);
        }

        /// <summary>Moves, shots and targets of all own units, original 0x43CF3C, reached through its button, original 0x437718.</summary>
        public void ShowMoves()
        {
            Info(0, $"Unit moves of {game.TextAt(Nation.At(NationOf(m.I16(BattleSide) == 0 ? 0 : 1)))}'s army.");
            Info(1, new string(' ', 28) + "mv  shunit set to attack");
            int line = 1;
            foreach (int u in Enumerable.Range(m.I16(BattleSide) == 0 ? 0 : SideUnits, SideUnits).Where(Alive))
            {
                Info(++line, new string(' ', 58));
                string name = UnitName(u);
                if (Get(u, BattleUnit.Label) != 0 && name.Length > 18) name = name[..18];
                name += " " + (Get(u, BattleUnit.Label) > 0 ? ShortTypeName(u) : "");
                char[] text = [.. name.PadRight(26)[..26], .. "        "];
                int moves = Get(u, BattleUnit.Moves), shots = Get(u, BattleUnit.Shots), target = Get(u, BattleUnit.Target);
                if (moves > 0) text[27] = (char)(byte)(moves + '0');
                if (shots > 0) text[33] = (char)(shots % 10 + '0');
                if (shots > 9) text[32] = (char)(byte)(shots / 10 + '0');
                string against = target < 0 ? "" : UnitName(target) + " " + (Get(target, BattleUnit.Label) > 0 ? ShortTypeName(target) : "");
                Info(line, new string(text) + against);
            }
            m.SetI16(LastInfoLine, line);
        }
    }
}
