using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

public sealed partial class Game
{
    /// <summary>The result of a battle that has just ended.</summary>
    public BattleOverDialog EndBattle() => new(this);

    /// <summary>How long the player wants to look at shots and attacks, original 0x437AA0.</summary>
    public PausesDialog BattlePauses() => new(this);

    /// <summary>The troops of both armies before and after. It has only an OK button.</summary>
    public sealed class BattleOverDialog : Dialog
    {
        private readonly Game game;
        private readonly GameMemory m;

        /// <summary>Original 0x458BC8.</summary>
        internal BattleOverDialog(Game game)
        {
            (this.game, m) = (game, game.m);
            bool attackerWins = Enumerable.Range(0, 20).Any(u => m.I16(BattleUnit.At(u) + BattleUnit.Troops) > 0);
            m.SetI16(ResultWinner, m.I16(BattleWords + (attackerWins ? 0 : 2)));
            m.SetI16(ResultLoser, m.I16(BattleWords + (attackerWins ? 2 : 0)));
            m.SetI16(ResultFirstUnit, attackerWins ? 0 : 20);
            m.SetI16(ResultWinnerNation, m.I16(Winner + Army.Owner));
            m.SetI16(ResultLoserNation, m.I16(Loser + Army.Owner));

            List<string> figures =
            [
                $"{Name(ResultWinnerNation)}'s  army  defeats  {Name(ResultLoserNation)}'s  army.", $"{Name(ResultWinnerNation)}'s army",
            ];
            Count(20, u => Army.UnitAt(m.I16(ResultWinner), u) + Unit.Type);
            Count(20, u => BattleUnit.At(m.I16(ResultFirstUnit) + u) + BattleUnit.Type);
            figures.Add($"{Name(ResultLoserNation)}'s army");
            Count(20, u => Army.UnitAt(m.I16(ResultLoser), u) + Unit.Type);
            int money = m.I16(Loser + Army.Money), supplies = m.I16(Loser + Army.Supplies);
            figures.Add($"The army of {Name(ResultWinnerNation)} captured {(money < 1 ? "no money." : $"{money} talents.")}");
            figures.Add($"The army of {Name(ResultWinnerNation)} captured {(supplies < 1 ? game.Spelled("no suuplies.") : $"{supplies} tons of supplies.")}");
            Figures = figures;

            // Troops of each type and in all; in both kinds of record the troops come right after the type.
            void Count(int units, Func<int, int> type)
            {
                int[] troops = new int[5];
                for (int u = 0; u < units; u++) troops[m.I16(type(u))] += m.I16(type(u) + 2);
                figures.AddRange(troops.Append(troops.Sum()).Select(Money));
            }
        }

        /// <summary>The terms that follow, or null.</summary>
        public Dialog? Next { get; private set; }

        public override IReadOnlyList<int> Numbers => [];

        public override IReadOnlyList<string> Figures { get; }

        private int Winner => Army.At(m.I16(ResultWinner));

        private int Loser => Army.At(m.I16(ResultLoser));

        private string Name(int nation) => game.TextAt(Nation.At(m.I16(nation)));

        /// <summary>
        /// Original 0x459220. The winner keeps what is left of its units and takes the loser's goods. A computer nation that is
        /// still the stronger one in the field may end the war; two human players settle it among themselves.
        /// </summary>
        public void Accept()
        {
            int winner = m.I16(ResultWinnerNation), loser = m.I16(ResultLoserNation), count = 0;
            for (int i = 0; i < Army.UnitCount; i++) m.SetI16(Army.UnitAt(m.I16(ResultWinner), i) + Unit.Troops, 0);
            for (int i = 0; i < Army.UnitCount; i++)
            {
                int from = BattleUnit.At(m.I16(ResultFirstUnit) + i);
                if (m.I16(from + BattleUnit.Troops) <= 0) continue;
                int unit = Army.UnitAt(m.I16(ResultWinner), count++);
                m.SetI16(unit + Unit.Troops, m.I16(from + BattleUnit.Troops));
                game.CopyString(from + BattleUnit.Name, unit + Unit.Name);
                m.SetI16(unit + Unit.Label, m.I16(from + BattleUnit.Label));
                m.SetI16(unit + Unit.Quality, Math.Max((short)6, m.I16(from + BattleUnit.Quality)));
                if (game.Random(4) == 0) m.SetI16(unit + Unit.Quality, Math.Min((short)9, (short)(m.I16(unit + Unit.Quality) + 1)));
                m.SetI16(unit + Unit.Type, m.I16(from + BattleUnit.Type));
            }
            int troops = game.ArmyTroops(m.I16(ResultWinner));
            game.TakeGoods(Winner, Loser);
            m.SetI16(Winner + Army.Supplies, Math.Min(m.I16(Winner + Army.Supplies), (short)(troops / 100)));
            game.DrawArmy(m.I16(ResultWinner));
            game.RemoveArmy(m.I16(ResultLoser));
            // The last units of both sides can fall together. The original keeps the winner on the map without a man, and a battle against it never ends.
            if (count == 0 && game.Fixed(Fixes.Weakness)) game.RemoveArmy(m.I16(ResultWinner));

            int unity = Nation.At(winner) + Nation.Unity;
            m.SetI16(unity, Math.Min((short)990, (short)(m.I16(unity) + 25)));
            game.Add16(Nation.At(loser) + Nation.Unity, -25);
            game.AddNews(game.NationName(winner), Text(" destroys army of "), game.NationName(loser), Text("."));
            (_, _, int winnerArmies, int loserArmies) = game.Power(winner, loser);
            m.SetI16(SelectedArmy, winner);         // the original passes the two nations on in these
            m.SetI16(SelectedFleet, loser);
            bool Human(int nation) => m.U8(Nation.At(nation) + Nation.Human) != 0;
            if (Human(winner) && Human(loser)) Next = new SettlementDialog(game);
            else if (winnerArmies < loserArmies && m.I16(Nation.At(loser) + Nation.Unity) > 500
                && m.I16(Nation.At(loser) + Nation.Cities) > 7 && game.Random(5) < 2) Next = new PeaceOfferDialog(game);
            Closed = true;
        }
    }

    /// <summary>What two nations and their armies are worth when they talk about peace.</summary>
    private (int Winner, int Loser, int WinnerArmies, int LoserArmies) Power(int winner, int loser)
    {
        int Worth(int nation) => m.I32(Nation.At(nation) + Nation.Wealth) / 100 * m.I16(Nation.At(nation) + Nation.Unity);
        int Armies(int nation) => Enumerable.Range(0, m.I16(ArmyCount)).Where(a => m.I16(Army.At(a) + Army.Owner) == nation).Sum(FieldStrength);
        return (Worth(winner), Worth(loser), Armies(winner), Armies(loser));
    }

    private short Reparations(int loser)
    {
        int quarter = m.I16(Nation.At(loser) + Nation.TaxBase) / 4;
        return (short)(Random(quarter) + m.I16(Nation.At(loser) + Nation.Cities) * 10 + quarter);
    }

    private const string HonourablePeace = "An honourable peace with no reparations or penalties.";

    /// <summary>A computer nation offers or asks for peace after a battle.</summary>
    public sealed class PeaceOfferDialog : Dialog
    {
        private readonly Game game;
        private readonly int winner, loser;

        /// <summary>
        /// Original 0x4577EC. Like <see cref="MakePeace"/> it restarts the random generator from the two nations' numbers and draws a
        /// sum. The original also has words for reparations here. They never show, because it only opens the dialog if the loser's
        /// armies are the stronger ones, and then the peace is an honourable one.
        /// </summary>
        internal PeaceOfferDialog(Game game)
        {
            this.game = game;
            (winner, loser) = (game.m.I16(SelectedArmy), game.m.I16(SelectedFleet));
            bool offer = game.m.U8(Nation.At(winner) + Nation.Human) == 0;
            game.m.SetI32(RandomSeed, winner + loser);
            game.Reparations(loser);
            Figures = [$"After {(offer ? "defeating you" : "losing to you")} in battle {game.TextAt(Nation.At(offer ? winner : loser))} are willing to end", HonourablePeace];
        }

        public override IReadOnlyList<int> Numbers => [winner, loser];

        public override IReadOnlyList<string> Figures { get; }

        /// <summary>Original 0x457C60.</summary>
        public void Accept()
        {
            game.MakePeace(winner, loser);
            Closed = true;
        }

        /// <summary>The war goes on, original 0x457C8C.</summary>
        public override void Cancel() => Closed = true;
    }

    /// <summary>
    /// Two human players agree on a sum after a battle. The dialog speaks of peace and of ending agreements, but the original
    /// only moves the money; the players have to change their relations themselves. Cancel is original 0x4586C8.
    /// </summary>
    public sealed class SettlementDialog : Dialog
    {
        private readonly Game game;
        private readonly GameMemory m;
        private readonly string[] terms;

        /// <summary>Original 0x457FA8.</summary>
        internal SettlementDialog(Game game)
        {
            (this.game, m) = (game, game.m);
            short winner = m.I16(SelectedArmy), loser = m.I16(SelectedFleet);
            m.SetI16(TermsWinner, winner);
            m.SetI16(TermsLoser, loser);
            int Limit(int nation) => m.I16(Nation.At(nation) + Nation.Cities) * 20 + m.I16(Nation.At(nation) + Nation.TaxBase) / 2;
            m.SetI16(TermsWinnerLimit, Limit(winner));
            m.SetI16(TermsLoserLimit, Limit(loser));
            short sum = game.Reparations(loser);
            m.SetI16(TermsSum, sum);
            (int winnerPower, int loserPower, int winnerArmies, int loserArmies) = game.Power(winner, loser);
            string first = $"{Name(TermsWinner)} has defeated {Name(TermsLoser)} in battle.", other = Name(TermsLoser);
            if (winnerPower < loserPower || winnerArmies < loserArmies)
            {
                terms = [first, HonourablePeace];
                m.SetI16(TermsSum, 0);
            }
            else terms =
            [
                first, other + " will end all current trading agreements.", other + " will end all current alliances.",
                $"{other} will pay reparations of {Padded(sum)} talents.",
            ];
        }

        private string Name(int nation) => game.TextAt(Nation.At(m.I16(nation)));

        public override IReadOnlyList<int> Numbers => [];       // they are in the game's memory

        /// <summary>The part that changes is original 0x4584B8.</summary>
        public override IReadOnlyList<string> Figures
        {
            get
            {
                short sum = m.I16(TermsSum);
                string amount = Padded(Math.Abs((int)sum)) + " talents";
                return
                [
                    .. terms, Name(TermsWinner), sum < 0 ? "will pay" : "will receive", amount,
                    Name(TermsLoser), sum < 0 ? "will receive" : "will pay", amount,
                ];
            }
        }

        /// <summary>Original 0x4585EC.</summary>
        public void Change(bool large, bool down)
        {
            short step = (short)(large ? 1000 : 100), sum = m.I16(TermsSum);
            m.SetI16(TermsSum, down ? Math.Max((short)-m.I16(TermsWinnerLimit), (short)(sum - step)) : Math.Min(m.I16(TermsLoserLimit), (short)(sum + step)));
        }

        /// <summary>Original 0x458688.</summary>
        public void Accept()
        {
            short sum = m.I16(TermsSum);
            if (game.Fixed(Fixes.Settlement))
            {
                bool harsh = terms.Length > 2;
                game.EndWar(m.I16(TermsWinner), m.I16(TermsLoser), harsh, sum);
                if (harsh) sum = 0;                     // paid already
            }
            game.Add32(Nation.At(m.I16(TermsWinner)) + Nation.Treasury, sum);
            game.Add32(Nation.At(m.I16(TermsLoser)) + Nation.Treasury, -sum);
            Closed = true;
        }
    }

    /// <summary>Its figures are original 0x436920, Cancel is original 0x436C8C.</summary>
    public sealed class PausesDialog : Dialog
    {
        private readonly GameMemory m;

        /// <summary>Original 0x4367E0.</summary>
        internal PausesDialog(Game game)
        {
            m = game.m;
            m.SetI16(DelayNation, Side(m.I16(BattleSide) == 0 ? 0 : 1));
            m.SetI16(DelayShot, m.I16(Nation.At(m.I16(DelayNation)) + Nation.ShotPause));
            m.SetI16(DelayAttack, m.I16(Nation.At(m.I16(DelayNation)) + Nation.AttackPause));
        }

        private int Side(int side) => m.I16(Army.At(m.I16(BattleWords + side * 2)) + Army.Owner);

        public override IReadOnlyList<int> Numbers => [];       // they are in the game's memory

        public override IReadOnlyList<string> Figures => [Seconds(m.I16(DelayShot)), Seconds(m.I16(DelayAttack))];

        private static string Seconds(int tenths) => $"{tenths / 10}.{tenths % 10}  secs";

        /// <summary>Between none and three seconds, original 0x436A54.</summary>
        public void Change(bool attacks, bool large, bool down)
        {
            int address = attacks ? DelayAttack : DelayShot, step = large ? 10 : 1;
            m.SetI16(address, down ? Math.Max((short)0, (short)(m.I16(address) - step)) : Math.Min((short)30, (short)(m.I16(address) + step)));
        }

        /// <summary>A computer nation takes over what its human enemy has chosen, original 0x436B64.</summary>
        public void Accept()
        {
            Set(m.I16(DelayNation), m.I16(DelayShot), m.I16(DelayAttack));
            for (int side = 0; side < 2; side++)
            {
                int nation = Side(side), other = Nation.At(Side(1 - side));
                if (m.U8(Nation.At(nation) + Nation.Human) == 0) Set(nation, m.I16(other + Nation.ShotPause), m.I16(other + Nation.AttackPause));
            }
            Closed = true;

            void Set(int nation, short shot, short attack)
            {
                m.SetI16(Nation.At(nation) + Nation.ShotPause, shot);
                m.SetI16(Nation.At(nation) + Nation.AttackPause, attack);
            }
        }
    }
}
