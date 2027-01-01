using System.Text;
using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

public sealed partial class Game
{
    /// <summary>The battle map, once <see cref="IGameEvents.StartBattle"/> has asked for it.</summary>
    public Battle BattleMap() => new(this);

    /// <summary>What the original does at <see cref="IGameEvents.StartBattle"/>, original 0x45C178.</summary>
    public Battle OpenBattle()
    {
        Battle battle = BattleMap();
        battle.Start();
        m.SetI16(LastInfoLine, -1);
        return battle;
    }

    /// <summary>
    /// A battle on the battle map, 14 by 12 squares. All of it lies in the game's memory, so that it can be saved, and this
    /// class only holds the rules. Its public methods are the map's clicks and buttons.
    /// </summary>
    public sealed partial class Battle(Game game)
    {
        public const int Width = 14, Height = 12;

        /// <summary>A square nobody stands on. Others hold the sign of a unit: its size and type, plus 20 for the defender.</summary>
        public const int Empty = 50;

        private const int SideUnits = 20;

        private readonly GameMemory m = game.m;

        private IGameEvents Events => game.events;

        // Units, by number.

        private short Get(int u, int field) => m.I16(BattleUnit.At(u) + field);

        private void Set(int u, int field, int value) => m.SetI16(BattleUnit.At(u) + field, value);

        private (short X, short Y) Place(int u) => (Get(u, BattleUnit.X), Get(u, BattleUnit.Y));

        private short TypeOf(int u, int field) => m.I16(UnitType.At(Get(u, BattleUnit.Type)) + field);

        private int Matchup(int u, int against) => m.I16(Matchups + Get(u, BattleUnit.Type) * 10 + Get(against, BattleUnit.Type) * 2);

        private static int SquareAt(int x, int y) => BattleGrid + x * 24 + y * 2;

        private short this[(short X, short Y) at]
        {
            get => m.I16(SquareAt(at.X, at.Y));
            set => m.SetI16(SquareAt(at.X, at.Y), value);
        }

        private static (short X, short Y) Inside(int x, int y) =>
            (Math.Max((short)0, Math.Min((short)(Width - 1), (short)x)), Math.Max((short)0, Math.Min((short)(Height - 1), (short)y)));

        private static int Distance((short X, short Y) a, (short X, short Y) b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

        /// <summary>What a square of the battle map holds: <see cref="Empty"/>, or a unit's sign.</summary>
        public int SquareContent(int x, int y) => m.I16(SquareAt(x, y));

        /// <summary>The squares of two units that are fighting at the moment, for the map to mark, original 0x4376E4.</summary>
        public IReadOnlyList<(short X, short Y)> Fighting { get; private set; } = [];

        // The sides.

        private int NationOf(int side) => m.I16(Army.At(m.I16(BattleWords + side * 2)) + Army.Owner);

        private bool IsHuman(int nation) => m.U8(Nation.At(nation) + Nation.Human) != 0;

        private IEnumerable<int> Own => Enumerable.Range(m.I16(BattleOwn), SideUnits);

        private IEnumerable<int> Enemies => Enumerable.Range(m.I16(BattleEnemies), SideUnits);

        private bool Alive(int u) => Get(u, BattleUnit.Troops) > 0;

        private bool Flag(int address) => m.U8(address) != 0;

        private bool Over => Flag(BattleOver);

        /// <summary>The computer moves the units of this turn, for itself or for a human player, original 0x438378.</summary>
        private bool ComputerMoves => !IsHuman(m.I16(BattleNation)) || m.I16(BattleSide) is 0 or 1 && Flag(ComputerGeneral + m.I16(BattleSide));

        /// <summary>Original 0x4383F8.</summary>
        private bool IsOwn(int u) => m.I16(BattleSide) switch { 0 => u < SideUnits, 1 => u >= SideUnits, _ => false };

        /// <summary>The last unit on a square, original 0x4383BC. The original only asks where there is one.</summary>
        private int UnitOn((short X, short Y) at)
        {
            for (int u = BattleUnit.Count - 1; u >= 0; u--)
                if (Alive(u) && Place(u) == at) return u;
            throw new InvalidDataException("No unit on this square.");
        }

        /// <summary>Puts a unit's sign on its square, original 0x437C40.</summary>
        private void Draw(int u) => this[Place(u)] = (short)(Math.Min((short)2, (short)(Get(u, BattleUnit.Troops) / (TypeOf(u, UnitType.StandardSize) / 3)))
            + Get(u, BattleUnit.Type) * 3 + (u < SideUnits ? 0 : 20));

        /// <summary>The window's title: who fights whom, and who is to do what. Part of original 0x439968.</summary>
        public string Title => $"{game.TextAt(Nation.At(NationOf(0)))}  v  {game.TextAt(Nation.At(NationOf(1)))}          "
            + $"{game.TextAt(Nation.At(m.I16(BattleNation)))}{(Flag(BattleFlag) ? " to move units." : " to place units.")}";

        /// <summary>
        /// Opens a new battle or one from a saved game, original 0x436FB4. The original also moves the information window next
        /// to the map and puts it back afterwards; where windows go is for the caller to decide.
        /// </summary>
        public void Start()
        {
            if (Flag(InBattle)) StartTurn();
            else Prepare();
            m.SetI16(BattleCursor, -1);
            m.SetI16(BattleSelected, -1);
            for (int i = 0; i < 3; i++) m.SetU8(ComputerGeneral + i, 0);        // also the flag for the end of the battle
            Play();
        }

        /// <summary>Original 0x437DE4.</summary>
        private void Prepare()
        {
            for (int side = 0; side < 2; side++)
            {
                int nation = Nation.At(NationOf(side)), other = Nation.At(NationOf(1 - side));
                if (m.U8(nation + Nation.Human) != 0) continue;
                game.Add16(Army.At(m.I16(BattleWords + side * 2)) + Army.Morale, 3);
                LineUp(m.I16(BattleWords + side * 2));
                m.SetI16(nation + Nation.ShotPause, m.I16(other + Nation.ShotPause));
                m.SetI16(nation + Nation.AttackPause, m.I16(other + Nation.AttackPause));
            }
            for (int i = 0; i < Width * Height; i++) m.SetI16(BattleGrid + i * 2, Empty);
            for (int u = 0; u < BattleUnit.Count; u++) Set(u, BattleUnit.Troops, 0);
            for (int side = 0; side < 2; side++)
                for (int i = 0; i < SideUnits; i++)
                {
                    int army = m.I16(BattleWords + side * 2), from = Army.UnitAt(army, i), u = side * SideUnits + i;
                    if (m.I16(from + Unit.Troops) <= 0) continue;
                    Set(u, BattleUnit.X, i % 13);
                    Set(u, BattleUnit.Y, side == 0 ? i / 13 : Height - 1 - i / 13);
                    Set(u, BattleUnit.Troops, m.I16(from + Unit.Troops));
                    game.CopyString(from + Unit.Name, BattleUnit.At(u) + BattleUnit.Name);
                    Set(u, BattleUnit.Label, m.I16(from + Unit.Label));
                    Set(u, BattleUnit.Quality, m.I16(from + Unit.Quality));
                    Set(u, BattleUnit.Type, m.I16(from + Unit.Type));
                    Set(u, BattleUnit.Shots, TypeOf(u, UnitType.Shots));
                    short morale = (short)(game.Random(Get(u, BattleUnit.Quality) << 2) + m.I16(Army.At(army) + Army.Morale));
                    Set(u, BattleUnit.Morale, Math.Max((short)60, Math.Min((short)90, morale)));
                    Draw(u);
                }
            m.SetU8(InBattle, 1);
            m.SetI16(BattleSide, 1);
            m.SetI16(BattleTurn, 0);
            StartTurn();
        }

        /// <summary>A computer nation's strongest units come first, original 0x437D10 with original 0x437CAC.</summary>
        private void LineUp(int army)
        {
            int Value(int i)
            {
                int unit = Army.UnitAt(army, i), type = m.I16(unit + Unit.Type);
                return m.I16(unit + Unit.Troops) * m.I16(Matchups + type * 10) / m.I16(Matchups + type * 2);
            }
            for (int i = 0; i < SideUnits - 1; i++)
            {
                int best = i;
                for (int j = i + 1; j < SideUnits; j++) if (Value(j) > Value(best)) best = j;
                if (best == i) continue;
                byte[] unit = m.At(Army.UnitAt(army, i), Army.UnitBytes).ToArray();
                m.Copy(Army.UnitAt(army, best), Army.UnitAt(army, i), Army.UnitBytes);
                unit.CopyTo(m.At(Army.UnitAt(army, best), Army.UnitBytes));
            }
        }

        /// <summary>Original 0x439968.</summary>
        private void StartTurn()
        {
            int side = m.I16(BattleSide) == 0 ? 0 : 1;
            m.SetI16(BattleNation, NationOf(side));
            m.SetI16(BattleEnemies, side == 0 ? SideUnits : 0);
            m.SetI16(BattleOwn, side == 0 ? 0 : SideUnits);

            int nearest = 100;
            foreach (int u in Own)
                foreach (int e in Enemies)
                    if (Alive(u) && Alive(e)) nearest = Math.Min(nearest, Distance(Place(u), Place(e)));
            foreach (int u in Own)
            {
                Set(u, BattleUnit.Target, -1);
                Set(u, BattleUnit.Moves, TypeOf(u, UnitType.Moves));
                // The computer advances in line until the armies are close.
                if (ComputerMoves && Get(u, BattleUnit.Type) != 1 && nearest > 2 && m.I16(BattleTurn) < 10) Set(u, BattleUnit.Moves, 1);
            }
            for (int i = 0; i < BattleUnit.Count; i++) m.SetI16(BattleTargets + i * 2, -1);
            game.Add16(BattleTurn, 1);
        }

        /// <summary>The computer plays until it is a human player's turn or the battle is over, original 0x439C84.</summary>
        private void Play()
        {
            while (ComputerMoves && !Over)
            {
                // The rest of this loop is original 0x439CE8.
                if (Flag(BattleFlag)) MoveComputerUnits();
                else PlaceComputerUnits();
                if (!Flag(BattleInterrupted)) FinishTurn();
            }
            if (Over) Finish();
        }

        /// <summary>The other side is next, once the attacks of this turn are fought, original 0x439C20.</summary>
        private void FinishTurn()
        {
            Events.BattleTurnEnds();
            if (m.I16(BattleSide) == 0)
            {
                if (Flag(BattleFlag)) m.SetI16(BattleSide, 1);
                else m.SetU8(BattleFlag, 1);        // the attacker has placed its units last, and moves first
            }
            else m.SetI16(BattleSide, 0);
            ClearSelection();
            FightAttacks();
            ClearSelection();
            if (!Over) StartTurn();
        }

        /// <summary>Original 0x437B8C.</summary>
        private void Finish()
        {
            m.SetU8(InBattle, 0);
            m.SetU8(BattleFlag, 0);
            Events.BattleEnds();
        }

        /// <summary>Original 0x438808, and original 0x437A60 with the same effect.</summary>
        public void ClearSelection()
        {
            m.SetI16(BattleCursor, -1);
            m.SetI16(BattleSelected, -1);
            m.SetI16(LastInfoLine, -1);
        }

        // What the player does.

        /// <summary>A click on a square, original 0x437308.</summary>
        public void Click(int x, int y, bool rightButton)
        {
            (short, short) at = ((short)x, (short)y);
            int selected = m.I16(BattleSelected);
            if (!rightButton)
            {
                if (this[at] < Empty) Select(at);
                else if (selected > -1)
                {
                    if (Flag(BattleFlag)) MoveSelected(at);
                    else PlaceSelected(at);
                }
            }
            else if (this[at] < Empty)
            {
                int u = UnitOn(at);
                if (IsOwn(u))
                {
                    Set(u, BattleUnit.Target, -1);
                    ShowUnit(u);
                }
                else if (selected > -1 && Get(selected, BattleUnit.Shots) > 0 && Get(selected, BattleUnit.Moves) > 0
                    && Distance(at, Place(selected)) <= TypeOf(selected, UnitType.Range))
                {
                    Shoot(selected, u);
                    if (Over) EndTurn();
                }
            }
        }

        /// <summary>Chooses an own unit, or sends the chosen one against an enemy next to it, original 0x43747C.</summary>
        private void Select((short X, short Y) at)
        {
            int u = UnitOn(at), selected = m.I16(BattleSelected);
            ShowUnit(u);
            m.SetI16(BattleCursor, at.X);
            m.SetI16(BattleCursor + 2, at.Y);
            if (IsOwn(u)) m.SetI16(BattleSelected, u);
            else if (selected < 0 || Get(selected, BattleUnit.Moves) < 1 || Distance(Place(selected), at) != 1) m.SetI16(BattleSelected, -1);
            else
            {
                Events.PlaySound(5);
                Set(selected, BattleUnit.Target, u);
                ClearSelection();
                ShowUnit(selected);
                Events.BattleActionCompleted();
            }
        }

        /// <summary>Original 0x43755C. The original tries twice if the first walk stops early.</summary>
        private void MoveSelected((short X, short Y) at)
        {
            int u = m.I16(BattleSelected);
            m.SetI16(BattleCursor, -1);
            Move(u, at);
            if (Distance(Place(u), at) > 0 && Get(u, BattleUnit.Moves) > 0) Move(u, at);
            Set(u, BattleUnit.Target, -1);
            Select(Place(u));
            if (Get(m.I16(BattleSelected), BattleUnit.Moves) == 0) ClearSelection();
        }

        /// <summary>Before the battle units go anywhere in the first three rows of their side, original 0x4375EC.</summary>
        private void PlaceSelected((short X, short Y) at)
        {
            if (!(m.I16(BattleSide) == 0 && at.Y < 3 || m.I16(BattleSide) == 1 && at.Y > 8)) return;
            Events.PlaySound(1);
            int u = m.I16(BattleSelected);
            short sign = this[Place(u)];
            this[Place(u)] = Empty;
            Set(u, BattleUnit.X, at.X);
            Set(u, BattleUnit.Y, at.Y);
            this[at] = sign;
            m.SetI16(BattleCursor, -1);
            m.SetI16(BattleSelected, -1);
            Events.BattleActionCompleted();
        }

        /// <summary>Original 0x437A94.</summary>
        public void EndTurn()
        {
            FinishTurn();
            Play();
        }

        /// <summary>The computer leads the player's army from here on, original 0x437AB8.</summary>
        public void LetComputerLead()
        {
            m.SetU8(ComputerGeneral + (m.I16(BattleSide) == 0 ? 0 : 1), 1);
            Play();
        }

        /// <summary>Original 0x437AD8.</summary>
        public void Surrender()
        {
            if (!Events.Confirm("Are you sure you want to surrender ?")) return;
            foreach (int u in Own)
            {
                if (!Alive(u)) continue;
                Remove(u);
                Events.Pause(1);
            }
            m.SetU8(BattleOver, 1);
            EndTurn();
        }

        // Moving, shooting and fighting.

        /// <summary>
        /// Walks a unit towards a square along a straight line, original 0x438D24. A unit led by the computer shoots at an enemy
        /// on that square as soon as it is in range, and stops next to it to attack.
        /// </summary>
        private void Move(int u, (short X, short Y) to)
        {
            int enemy = -1;
            if (this[to] < Empty && !IsOwn(UnitOn(to))) enemy = UnitOn(to);
            (short x, short y) = Place(u);
            short dx = (short)Math.Abs(to.X - x), dy = (short)Math.Abs(to.Y - y);
            int stepX = Math.Sign(to.X - x), stepY = Math.Sign(to.Y - y);
            bool steep = dx < dy;
            if (steep) (dx, dy) = (dy, dx);
            short error = (short)(dy * 2 - dx), count = 1;
            do
            {
                bool walk = true;
                if (ComputerMoves)
                {
                    bool archers = Get(u, BattleUnit.Type) == UnitType.Archers, shots = Get(u, BattleUnit.Shots) > 0;
                    if (enemy > -1 && Distance(Place(u), to) == 1 && Get(u, BattleUnit.Moves) > 0
                        && (Get(u, BattleUnit.Moves) < 2 || !shots) && (!archers || !shots))
                    {
                        Set(u, BattleUnit.Target, enemy);
                        walk = false;
                        count = 1000;
                    }
                    if (enemy > -1 && Get(u, BattleUnit.Moves) > 0 && shots && Get(u, BattleUnit.Target) == -1
                        && Distance(Place(u), to) <= TypeOf(u, UnitType.Range) && Alive(enemy))
                    {
                        Shoot(u, enemy);
                        walk = false;
                    }
                }
                if (!walk) continue;
                while (error > -1)
                {
                    if (steep) x += (short)stepX;
                    else y += (short)stepY;
                    error -= (short)(dx * 2);
                    if (error > 0) Step();
                }
                if (error > -1000)
                {
                    if (steep) y += (short)stepY;
                    else x += (short)stepX;
                    error += (short)(dy * 2);
                    count++;
                    Step();
                }
            }
            while (count <= dx);

            // One step along the line or around whatever is in the way, original 0x438A6C.
            void Step()
            {
                bool halted = false;
                if (ComputerMoves && Get(u, BattleUnit.Moves) == 1 && StrongerEnemyNextTo(u, (x, y)))
                {
                    halted = true;
                    Set(u, BattleUnit.Moves, 0);
                }
                (short X, short Y) next = (x, y);
                if (next != to)
                {
                    (short X, short Y) one = next, other = next, at = Place(u);
                    if (stepX == 0) (one.X, other.X) = ((short)(x + 1), (short)(x - 1));
                    else if (stepY == 0) (one.Y, other.Y) = ((short)(y + 1), (short)(y - 1));
                    else
                    {
                        one = ((short)(at.X + stepX), at.Y);
                        other = (at.X, (short)(at.Y + stepY));
                        if (steep) (one, other) = (other, one);
                    }
                    int straight = Cost(next), first = Cost(one), second = Cost(other);
                    if (first < straight || second < straight) next = second < first ? other : one;
                }
                if (Get(u, BattleUnit.Moves) <= 0 || (Get(u, BattleUnit.Target) > -1 && ComputerMoves) || Cost(next) >= 10 || halted)
                {
                    (error, count) = (-1000, 1000);
                    return;
                }
                Events.PlaySound(1);
                short sign = this[Place(u)];
                this[Place(u)] = Empty;
                Set(u, BattleUnit.X, next.X);
                Set(u, BattleUnit.Y, next.Y);
                this[next] = sign;
                game.Add16(BattleUnit.At(u) + BattleUnit.Moves, -1);
                Events.BattleActionCompleted();
                Events.Pause(1);
            }

            // 1 for a free square next to both the unit and the line, otherwise 10, original 0x438848.
            int Cost((short X, short Y) at) => at.X is >= 0 and < Width && at.Y is >= 0 and < Height && this[at] == Empty
                && Distance((x, y), at) <= 1 && Distance(Place(u), at) <= 1 ? 1 : 10;
        }

        /// <summary>Original 0x4389AC.</summary>
        private bool StrongerEnemyNextTo(int u, (short X, short Y) at)
        {
            bool found = false;
            foreach ((short, short) near in Around(at, 1))
                if (this[near] < Empty && !IsOwn(UnitOn(near)) && IsStronger(UnitOn(near), u)) found = true;
            return found;
        }

        private static IEnumerable<(short X, short Y)> Around((short X, short Y) at, int distance)
        {
            for (int dx = -distance; dx <= distance; dx++)
                for (int dy = -distance; dy <= distance; dy++) yield return Inside(at.X + dx, at.Y + dy);
        }

        private int Strength(int u, int against) =>
            Get(u, BattleUnit.Troops) * Get(u, BattleUnit.Quality) / 100 * Get(u, BattleUnit.Morale) * Matchup(u, against);

        /// <summary>At least as strong, to be exact, original 0x438904.</summary>
        private bool IsStronger(int enemy, int u) => Strength(u, enemy) <= Strength(enemy, u);

        /// <summary>Half the most a volley can do, original 0x43845C. It does double below the longest range.</summary>
        private short VolleyStrength(int u, int target)
        {
            int troops = Get(u, BattleUnit.Troops);
            short strength = (short)(troops * Get(u, BattleUnit.Quality) * Get(u, BattleUnit.Morale) * TypeOf(target, UnitType.Exposure) / (troops * 5 + 150000));
            if (Distance(Place(u), Place(target)) < TypeOf(u, UnitType.Range)) strength += strength;
            return (short)(Math.Min(strength, Math.Min((short)(troops / 3), (short)(Get(target, BattleUnit.Troops) / 2))) + 1);
        }

        /// <summary>Original 0x43910C.</summary>
        private void Shoot(int u, int target)
        {
            Events.PlaySound(Get(u, BattleUnit.Type) == UnitType.Archers ? 3 : 4);
            game.Add16(BattleUnit.At(u) + BattleUnit.Shots, -1);
            game.Add16(BattleUnit.At(u) + BattleUnit.Moves, -1);
            Set(u, BattleUnit.Target, -1);
            short strength = VolleyStrength(u, target);
            short losses = (short)(game.Random(strength) + game.Random(strength));
            DescribeUnit(0, u);
            Info(3, " ");
            Info(4, " SHOOTS AT");
            Info(5, " ");
            DescribeUnit(6, target);
            Info(9, " ");
            game.Add16(BattleUnit.At(target) + BattleUnit.Morale, -Math.Min((short)3, (short)(losses * 35 / (Get(target, BattleUnit.Troops) + 1))));
            game.Add16(BattleUnit.At(target) + BattleUnit.Troops, -losses);
            TestMorale(target);
            Info(10, Alive(target) ? $"TROOP LOSSES  {Money(losses)}" : "Unit destroyed !");
            m.SetI16(LastInfoLine, 10);
            Fighting = [Place(u), Place(target)];
            Events.BattleActionCompleted();
            if (ComputerMoves) Events.Pause(m.I16(Nation.At(m.I16(BattleNation)) + Nation.ShotPause));
            Fighting = [];
            if (Alive(target)) Draw(target);
        }

        /// <summary>The attacks set during a turn, original 0x4393EC.</summary>
        private void FightAttacks()
        {
            foreach (int u in Own)
            {
                int target = Get(u, BattleUnit.Target);
                if (!Alive(u) || target < 0 || !Alive(target)) continue;
                Events.PlaySound(5);
                // Up to four attackers help each other.
                int helpers = Math.Min((short)4, (short)Attackers(target));
                int troops = Get(u, BattleUnit.Troops), targetTroops = Get(target, BattleUnit.Troops);
                int attack = Matchup(u, target) * troops * (Get(u, BattleUnit.Quality) * 10 + Get(u, BattleUnit.Morale)) / 2000 + 12;
                int defence = Matchup(target, u) * targetTroops * (Get(target, BattleUnit.Quality) * 10 + Get(target, BattleUnit.Morale)) / 2000 + 12;

                int limit = troops * defence / attack / 12 + 1;
                int losses = Math.Min(30000, (game.Random(limit) + game.Random(limit)) * (5 - helpers) / 5);
                losses = Math.Min((short)losses, (short)(troops * 4 / 10)) + 1;
                limit = targetTroops * attack / defence / 10 + 1;
                int targetLosses = Math.Min(30000, (game.Random(limit) + game.Random(limit)) * (helpers * 2 + 5) / 5);
                targetLosses = Math.Min((short)targetLosses, (short)(targetTroops * 4 / 10)) + 1;

                DescribeUnit(0, u);
                Info(3, " ");
                Info(4, " ATTACKS");
                Info(5, " ");
                DescribeUnit(6, target);
                Info(9, " ");
                Info(10, "UNIT  LOSSES");
                bool won = targetTroops / targetLosses < troops / losses;
                Set(u, BattleUnit.Morale, Math.Min((short)99, (short)(Get(u, BattleUnit.Morale) + (won ? 2 : -3))));
                Set(target, BattleUnit.Morale, Math.Min((short)99, (short)(Get(target, BattleUnit.Morale) + (won ? -3 : 2))));
                game.Add16(BattleUnit.At(u) + BattleUnit.Troops, -losses);
                game.Add16(BattleUnit.At(target) + BattleUnit.Troops, -targetLosses);
                TestMorale(u);
                Info(11, "Attacker  " + (Get(u, BattleUnit.Troops) == 0 ? "routed" : Money(losses)));
                TestMorale(target);
                Info(12, "Defender  " + (Get(target, BattleUnit.Troops) == 0 ? "routed" : Money(targetLosses)));
                m.SetI16(LastInfoLine, 12);
                Fighting = [Place(u), Place(target)];
                Events.BattleActionCompleted();
                Events.Pause(m.I16(Nation.At(m.I16(BattleNation)) + Nation.AttackPause));
                Fighting = [];
                if (Alive(u)) Draw(u);
                if (Alive(target)) Draw(target);
            }
        }

        /// <summary>How many of this side's units are set to attack an enemy, original 0x438420.</summary>
        private int Attackers(int target) => Own.Count(u => Get(u, BattleUnit.Target) == target);

        /// <summary>Takes a unit off the map, original 0x438F78.</summary>
        private void Remove(int u)
        {
            Set(u, BattleUnit.Troops, 0);
            this[Place(u)] = Empty;
        }

        /// <summary>
        /// A unit left too small or without spirit is gone, which disheartens its side and cheers the other, original 0x438FB0.
        /// </summary>
        private void TestMorale(int u)
        {
            short morale = Get(u, BattleUnit.Morale);
            if (TypeOf(u, UnitType.StandardSize) / 25 <= Get(u, BattleUnit.Troops) && morale > 19
                && (morale > 39 || game.Random(morale) + game.Random(morale) > 29)) return;
            Remove(u);
            int friends = u < SideUnits ? 0 : SideUnits;
            for (int i = friends; i < friends + SideUnits; i++)
            {
                if (!Alive(i)) continue;
                game.Add16(BattleUnit.At(i) + BattleUnit.Morale, -6);
                if (Get(i, BattleUnit.Morale) < 30) Remove(i);
            }
            for (int i = SideUnits - friends; i < 2 * SideUnits - friends; i++)
            {
                if (!Alive(i)) continue;
                Set(i, BattleUnit.Morale, Math.Min((short)99, (short)(Get(i, BattleUnit.Morale) + 5)));
                if (Get(i, BattleUnit.Target) == u) Set(i, BattleUnit.Target, -1);
            }
            if (!Enumerable.Range(0, SideUnits).Any(Alive) || !Enumerable.Range(SideUnits, SideUnits).Any(Alive)) m.SetU8(BattleOver, 1);
        }
    }
}
