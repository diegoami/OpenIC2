using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

public sealed partial class Game
{
    /// <summary>The part of 0x45B2BC that opens the dialog of international relations.</summary>
    public PoliticsDialog Politics() => new(this);

    /// <summary>
    /// The player proposes relations with every nation; they take effect together. Cancel is original 0x453388.
    /// </summary>
    public sealed class PoliticsDialog : Dialog
    {
        private readonly Game game;
        private readonly GameMemory m;
        private readonly short[] wanted = new short[NationCount];

        /// <summary>Original 0x452B48.</summary>
        internal PoliticsDialog(Game game)
        {
            (this.game, m) = (game, game.m);
            for (int n = 0; n < NationCount; n++) wanted[n] = Math.Max((short)0, Current(n));
        }

        public override IReadOnlyList<int> Numbers => [.. wanted.Select(w => (int)w)];

        private short Current(int nation) => m.I16(game.CurrentNationRecord + Nation.Relations + nation * 2);

        private bool IsHuman(int nation) => m.U8(Nation.At(nation) + Nation.Human) != 0;

        private void Refuse(string before, int nation, string after) => game.events.Refuse(before + game.TextAt(Nation.At(nation)) + after);

        /// <summary>Original 0x452C9C.</summary>
        public void Propose(int nation, int relation)
        {
            int self = m.I16(CurrentNation);
            if (nation == self || relation == wanted[nation] || m.I16(Nation.At(nation) + Nation.Unity) <= 0) return;
            if (game.JointAllies(self, nation))
            {
                game.events.Refuse("The joint alliance lasts while both seats are led by players.");
                return;
            }
            switch (relation)
            {
                case Relation.Peace: ProposePeace(nation); break;
                case Relation.Trade: ProposeTrade(nation); break;
                case Relation.Alliance: ProposeAlliance(nation); break;
                case Relation.War: wanted[nation] = Relation.War; break;
            }
        }

        /// <summary>Original 0x452D94.</summary>
        private void ProposePeace(int nation)
        {
            if (!IsHuman(nation) && Current(nation) == Relation.War) Refuse("", nation, " does not want to make peace at this time.");
            else if (wanted[nation] > 0) wanted[nation] = Relation.Peace;
        }

        /// <summary>Original 0x452E94. A nation with three partners trades with the player only if it has offered to.</summary>
        private void ProposeTrade(int nation)
        {
            int partners = game.TradePartners(nation);
            if (Current(nation) == Relation.Trade && wanted[nation] != Relation.Trade) partners--;
            bool offered = m.I16(PendingOffer + 2) == Relation.Trade && m.I16(PendingOffer) == nation;
            if (wanted.Count(w => w == Relation.Trade) == 3) game.events.Refuse("You can only trade with 3 nations.");
            else if (Current(nation) < 0) Refuse("", nation, " does not want to trade with you.");
            else if ((partners == 3 && !offered) || Current(nation) > Relation.Trade) Refuse("You cannot trade with ", nation, ".");
            else wanted[nation] = Relation.Trade;
        }

        /// <summary>Original 0x4530D8. A computer nation allies only with a player who has no war and no ally at war.</summary>
        private void ProposeAlliance(int nation)
        {
            bool war = false;
            for (int n = 0; n < NationCount; n++)
                if (wanted[n] == Relation.War || (wanted[n] == Relation.Alliance && game.IsAtWar(n))) war = true;
            if (!IsHuman(nation) && (war || game.IsAtWar(m.I16(CurrentNation)) || Current(nation) < 0))
                Refuse("", nation, " does not want to ally with your nation.");
            else wanted[nation] = Relation.Alliance;
        }

        /// <summary>Original 0x453230. A new partner with three others drops the poorest of them.</summary>
        public void Accept()
        {
            short self = m.I16(CurrentNation);
            for (int n = 0; n < NationCount; n++)
            {
                if (wanted[n] != Relation.Trade || Current(n) != Relation.Peace || game.TradePartners(n) != 3) continue;
                short least = 20000;
                int poorest = -1;
                for (int other = 0; other < NationCount; other++)
                {
                    short taxBase = m.I16(Nation.At(other) + Nation.TaxBase);
                    if (m.I16(Nation.At(n) + Nation.Relations + other * 2) == Relation.Trade && taxBase < least) (poorest, least) = (other, taxBase);
                }
                game.SetRelation(n, poorest, Relation.Peace);
            }
            for (int n = 0; n < NationCount; n++)
                if (Current(n) != wanted[n] && (Current(n) > -1 || wanted[n] == Relation.War)) game.SetRelation(self, n, wanted[n]);
            m.SetI16(game.CurrentNationRecord + Nation.Relations + self * 2, Relation.Peace);
            game.events.RefreshWindows();
            Closed = true;
        }
    }

    /// <summary>Original 0x4499C0.</summary>
    private int TradePartners(int nation) => Enumerable.Range(0, NationCount)
        .Count(n => m.I16(Nation.At(nation) + Nation.Relations + n * 2) == Relation.Trade);

    /// <summary>Original 0x449CD8.</summary>
    private bool IsAtWar(int nation) => Enumerable.Range(0, NationCount)
        .Any(n => m.I16(Nation.At(nation) + Nation.Relations + n * 2) == Relation.War);
}
