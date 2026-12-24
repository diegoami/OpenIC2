using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

public sealed partial class Game
{
    /// <summary>
    /// Plays the computer nations' turns until a human player's turn starts or a battle opens, original 0x451FDC. To be called
    /// again after a battle, as original 0x45C1C8 does; the nation whose turn it was then has its whole turn once more, as in the original.
    /// </summary>
    public void Play()
    {
        ClearRecords();
        while (m.U8(InBattle) == 0 && !CurrentIsHuman && AnyHuman)
        {
            ClearRecords();
            PlayComputerTurn();
        }
        if (CurrentIsHuman) StartHumanTurn();
    }

    /// <summary>
    /// The computer leads every nation until it is the first one's turn again. The original has nothing like it: without a human
    /// player its game ends. It is for games to watch, and for comparing with such games of the original, whose program had
    /// been changed to go on. No nation may have a human player.
    /// </summary>
    public void PlayRound()
    {
        ClearRecords();
        do
        {
            ClearRecords();
            PlayComputerTurn();
        }
        while (m.I16(CurrentSeat) != 0 && m.U8(InBattle) == 0);
        m.SetI16(PendingOffer, -1);
        OpenHumanTurn();
    }

    /// <summary>Original 0x449050.</summary>
    public bool AnyHuman => Enumerable.Range(0, NationCount).Any(n => m.U8(Nation.At(n) + Nation.Human) != 0);

    /// <summary>
    /// The turn of the current nation, led by the computer, original 0x44FA20. If a battle opens, the turn is not over yet.
    /// </summary>
    public void PlayComputerTurn()
    {
        if (m.I16(CurrentNationRecord + Nation.Unity) > 0)
        {
            events.TurnStarts();
            ConductDiplomacy();
            ManageNation();
            MoveComputerArmies();
            MoveComputerFleets();
        }
        if (m.U8(InBattle) == 0) NextSeat();
    }

    private void NextSeat()
    {
        m.SetI16(CurrentSeat, (m.I16(CurrentSeat) + 1) % NationCount);
        m.SetI16(CurrentNation, m.I16(SeatOrder + m.I16(CurrentSeat) * 2));
        if (m.I16(CurrentSeat) == 0) AdvanceCalendar();
    }

    /// <summary>The main window's title, original 0x45C084.</summary>
    public string TurnTitle => $"Imperial Conquest 2    {TextAt(CurrentNationRecord)}'s turn   ({TextAt(CurrentNationRecord + Nation.Leader)})";

    /// <summary>Fills the places of armies and fleets that are gone with the last ones, original 0x44ADB0.</summary>
    private void ClearRecords()
    {
        for (int a = m.I16(ArmyCount) - 1; a >= 0; a--)
        {
            if (m.I16(Army.At(a) + Army.Owner) != -1) continue;
            // The rest of this loop is original 0x44ABE0.
            int last = m.I16(ArmyCount) - 1;
            for (int f = 0; f < m.I16(FleetCount); f++)
                if (m.I16(Fleet.At(f) + Fleet.Army) == last) m.SetI16(Fleet.At(f) + Fleet.Army, a);
            m.Copy(Army.At(last), Army.At(a), ArmyBytes);
            m.SetI16(ArmyCount, last);
        }
        for (int f = m.I16(FleetCount) - 1; f >= 0; f--)
        {
            if (m.I16(Fleet.At(f) + Fleet.Owner) != -1) continue;
            int last = m.I16(FleetCount) - 1;
            m.Copy(Fleet.At(last), Fleet.At(f), FleetBytes);        // original 0x44AD7C
            m.SetI16(FleetCount, last);
        }
    }

    /// <summary>
    /// A human player's turn, original 0x452034. Now and then a computer nation offers trade or an alliance. The leader is
    /// overthrown if things are bad enough, when the whole map is taken, and in 250 BC, when the game ends.
    /// </summary>
    public void StartHumanTurn()
    {
        int nation = m.I16(CurrentNation), record = CurrentNationRecord;
        short RelationOf(int a, int b) => m.I16(Nation.At(a) + Nation.Relations + b * 2);
        short TaxBase(int n) => m.I16(Nation.At(n) + Nation.TaxBase);

        m.SetI16(PendingOffer, -1);
        int other = Random(NationCount);
        if (RelationOf(nation, other) == Relation.Peace && m.I16(Nation.At(other) + Nation.Unity) > 0 && Random(3) == 0
            && m.U8(Nation.At(other) + Nation.Human) == 0)
        {
            short poorest = 0;
            if (TradePartners(nation) >= 3)
            {
                poorest = 20000;
                for (int n = 0; n < NationCount; n++)
                    if (RelationOf(nation, n) == Relation.Trade) poorest = Math.Min(poorest, TaxBase(n));
            }
            // An original oddity: it only offers trade if it already has a partner that is poorer than the player.
            if (poorest < TaxBase(other) && Enumerable.Range(0, NationCount).Any(n => RelationOf(other, n) == Relation.Trade && TaxBase(n) < TaxBase(nation)))
                Offer(Relation.Trade);
            if (AreNeighbours(nation, other) && !IsAtWar(nation)) Offer(Relation.Alliance);
        }
        OpenHumanTurn();
        int treasury = m.I32(record + Nation.Treasury);
        if (m.I16(Year) == 250 || m.I16(record + Nation.Cities) > 333 || m.I16(record + Nation.Unity) < 400
            || treasury < m.I32(record + Nation.Wealth) / -500 || treasury < -20000) DeposeLeader(m.I16(CurrentNation));

        void Offer(int relation)
        {
            m.SetI16(PendingOffer, other);
            m.SetI16(PendingOffer + 2, relation);
        }
    }

    /// <summary>Original 0x45AC5C, without the windows.</summary>
    public void OpenHumanTurn()
    {
        SelectNation(m.I16(CurrentNation));
        events.TurnStarts();
        m.SetI16(SelectedArmy, -1);
        m.SetI16(SelectedFleet, -1);
        int other = m.I16(PendingOffer), relation = m.I16(PendingOffer + 2);
        if (other > -1 && m.I16(CurrentNationRecord + Nation.Relations + other * 2) != relation)
            events.Refuse($"{TextAt(Nation.At(other))} wants to {(relation == Relation.Trade ? "trade" : "form an alliance")} with {TextAt(CurrentNationRecord)}.");
    }

    /// <summary>The nation whose affairs the player looks at, original 0x45B660. It is saved with the game.</summary>
    public void SelectNation(int nation) => m.SetI16(CurrentNationRecord + Nation.ShownNation, nation);

    /// <summary>
    /// What the player may have forgotten, before the turn ends: original 0x459828. Empty if the original does not ask at all,
    /// original 0x45AF00; it asks for less than it then complains about, so a fleet in need of repair is not enough. At most
    /// five complaints fit in its window.
    /// </summary>
    public IReadOnlyList<string> EndTurnWarnings()
    {
        List<string> warnings = [];
        bool ask = false;
        for (int a = 0; a < m.I16(ArmyCount); a++)
        {
            int army = Army.At(a);
            if (m.I16(army + Army.Owner) == m.I16(CurrentNation) && m.I16(army + Army.Cell) > -1 && !HasMoved(a)) CheckArmy(a, FindSupplies(a) > -1);
        }
        for (int f = 0; f < m.I16(FleetCount); f++)
        {
            int fleet = Fleet.At(f);
            if (m.I16(fleet + Fleet.Owner) != m.I16(CurrentNation) || m.I16(fleet + Fleet.Countdown) != -1 || HasSailed(f)) continue;
            if (m.I16(fleet + Fleet.Condition) < 65)
            {
                warnings.Add("A fleet of yours needs repairing.");
                ask |= Fixed(Fixes.FleetWarning);
            }
            if (CityOfNationNextTo(m.I16(CurrentNation), m.I16(fleet + Fleet.X), m.I16(fleet + Fleet.Y)) == -1) Warn("One of your fleets is not docked at its own city.");
            bool harbour = FindHarbour(f) > -1;
            if (m.I16(fleet + Fleet.Supplies) < m.I16(fleet + Fleet.Ships) / 5 && harbour) Warn("A fleet of yours needs supplies.");
            if (m.I16(fleet + Fleet.Army) > -1) CheckArmy(m.I16(fleet + Fleet.Army), harbour);
        }
        return ask && CurrentIsHuman ? [.. warnings.Take(5)] : [];

        void CheckArmy(int a, bool canSupply)
        {
            if (SupplyRate(a) < 20 && canSupply) Warn("An army of yours needs supplies.");
            if (m.I16(Army.At(a) + Army.Money) < Wages(a)) Warn("An army of yours cannot afford to pay its mercenary units.");
        }
        void Warn(string text)
        {
            ask = true;
            warnings.Add(text);
        }
    }

    /// <summary>Supplies for every 10,000 men. With its wages original 0x459740, and original 0x45AE68 once more.</summary>
    private short SupplyRate(int a) => (short)(m.I16(Army.At(a) + Army.Supplies) * 10000 / ArmyTroops(a));

    /// <summary>What an army's mercenaries cost in a season.</summary>
    private short Wages(int a)
    {
        short wages = 0;
        for (int u = 0; u < Army.UnitCount; u++)
        {
            int unit = Army.UnitAt(a, u);
            if (m.I16(unit + Unit.Troops) > 0 && m.I16(unit + Unit.Label) > 0)
                wages += (short)(m.I16(unit + Unit.Troops) / 200 * m.I16(UnitType.At(m.I16(unit + Unit.Type)) + UnitType.Price) * m.I16(unit + Unit.Quality) / 5);
        }
        return wages;
    }

    /// <summary>
    /// An army no longer has the moves of a new turn, original 0x44AAB4. The original multiplies supplies by troops where it
    /// must mean to divide, so that hardly any army counts as short of supplies here.
    /// </summary>
    private bool HasMoved(int a)
    {
        int troops = ArmyTroops(a);
        short moves = (short)(10 - Math.Min((short)5, (short)(troops / 20000)));
        int supplies = m.I16(Army.At(a) + Army.Supplies);
        if ((short)(Fixed(Fixes.Hunger) ? supplies * 10000 / troops : supplies * troops / 10000) < 10) moves--;
        return moves != m.I16(Army.At(a) + Army.Moves);
    }

    /// <summary>The same for a fleet, original 0x44AB0C.</summary>
    private bool HasSailed(int f)
    {
        int fleet = Fleet.At(f);
        short moves = (short)(30 - (short)((m.I16(fleet + Fleet.Ships) - 50) / 10)), condition = m.I16(fleet + Fleet.Condition);
        if (m.I16(fleet + Fleet.Army) > -1) moves -= (short)(ArmyTroops(m.I16(fleet + Fleet.Army)) / 100 / m.I16(fleet + Fleet.Ships) + 1);
        if (m.I16(fleet + Fleet.Supplies) == 0) moves -= 3;
        if (condition < 70) moves -= (short)((70 - condition) / 4);
        return moves != m.I16(fleet + Fleet.Moves);
    }

    /// <summary>The player's turn is over, the part of original 0x45B0A8 after its question.</summary>
    public void EndTurn()
    {
        NextSeat();
        Play();
    }

    /// <summary>The computer takes over a human player's nation, under a new leader, original 0x449078.</summary>
    private void HandToComputer(int nation)
    {
        bool humansTurn = CurrentIsHuman;
        m.SetU8(Nation.At(nation) + Nation.Human, 0);
        CopyString(LeaderName(nation, Random(LeaderNamesPerNation)), Nation.At(nation) + Nation.Leader);
        if (AnyHuman && !humansTurn) Play();
    }

    /// <summary>
    /// The player whose turn it is gives up, original 0x45B24C. If <see cref="AnyHuman"/> is false afterwards the game is over.
    /// </summary>
    public void Abdicate()
    {
        if (!events.Confirm("Are you sure you want to abdicate ?")) return;
        HandToComputer(m.I16(CurrentNation));
        if (AnyHuman) EndTurn();
    }

    /// <summary>
    /// What the original does when a human player is overthrown, original 0x45C238: the computer takes the nation over, and
    /// other human players go on. To be called from <see cref="IGameEvents.HumanLeaderFalls"/>, after telling the player.
    /// </summary>
    public void LeaveToComputer()
    {
        HandToComputer(m.I16(FallenLeader));
        if (m.I16(CurrentNation) == m.I16(FallenLeader) && AnyHuman) EndTurn();
    }
}
