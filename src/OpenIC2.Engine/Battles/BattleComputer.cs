using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

public sealed partial class Game
{
    /// <summary>How the computer leads an army on the battle map.</summary>
    public sealed partial class Battle
    {
        /// <summary>
        /// Places the units by type in one of five formations, original 0x4381A4. Each type gets three squares in three rows; more
        /// than nine units of a type end up on top of each other.
        /// </summary>
        private void PlaceComputerUnits()
        {
            foreach (int u in Own) if (Alive(u)) this[Place(u)] = Empty;
            int formation = (short)game.Random(5);
            (int front, int back) = m.I16(BattleOwn) == 0 ? (2, -1) : (9, 1);
            for (int group = 0; group < 4; group++)
            {
                int type = m.I16(Formations + formation * 8 + group * 2), x = group * 3 + 1, y = front;
                PlaceType();
                if (type != 1) continue;
                type = 2;           // archers go behind these
                PlaceType();

                void PlaceType()
                {
                    foreach (int u in Own)
                    {
                        if (!Alive(u) || Get(u, BattleUnit.Type) != type) continue;
                        Events.PlaySound(1);
                        (int X, int Y) at = (x, y);
                        if (game.Fixed(Fixes.Placement) && this[((short)x, (short)y)] != Empty)
                            at = (from row in Enumerable.Range(0, 3) from column in Enumerable.Range(0, Width) select (X: column, Y: front + back * row))
                                .Where(s => this[((short)s.X, (short)s.Y)] == Empty).MinBy(s => Math.Abs(s.X - x));
                        Set(u, BattleUnit.X, at.X);
                        Set(u, BattleUnit.Y, at.Y);
                        Draw(u);
                        Events.BattleActionCompleted();
                        if (++x != group * 3 + 4) continue;
                        x = group * 3 + 1;
                        if (y + back != front + back * 3) y += back;
                    }
                }
            }
        }

        private bool AskTakeOver()
        {
            if (!IsHuman(m.I16(BattleNation)) || !Events.TakeOver()) return Flag(BattleInterrupted);
            m.SetU8(BattleInterrupted, 1);
            m.SetU8(ComputerGeneral + (m.I16(BattleSide) == 0 ? 0 : 1), 0);
            return true;
        }

        /// <summary>Original 0x43A31C.</summary>
        private void MoveComputerUnits()
        {
            m.SetU8(BattleInterrupted, 0);
            for (int i = 0; i < 5; i++)
            {
                int type = m.I16(ComputerOrder + i * 2);
                foreach (int u in Own)
                {
                    if (!Alive(u) || Get(u, BattleUnit.Type) != type || Flag(BattleInterrupted)) continue;
                    // Each type has its favourite enemies.
                    int target = type switch
                    {
                        0 => ChooseTarget(type, 2, 0, -1),
                        1 or 4 => ChooseTarget(type, 1, -1),
                        _ => ChooseTarget(type, -1),
                    };
                    m.SetI16(BattleTargets + u * 2, target);
                    if (!Over) Advance(u, target);
                    AskTakeOver();
                }
            }
            if (Over || Flag(BattleInterrupted)) return;
            AttackNeighbours();
            MoveIdleUnits();
        }

        private int ChooseTarget(int type, params ReadOnlySpan<int> preferences)
        {
            int target = -1;
            foreach (int preference in preferences)
                if (target == -1) target = WeakestEnemy(type, preference);
            return target;
        }

        /// <summary>
        /// The easiest enemy of a type (-1 for any) for units of a type, original 0x439E08. Up to three others going for the same
        /// one make it more attractive, a fourth less.
        /// </summary>
        private int WeakestEnemy(int type, int enemyType)
        {
            int found = -1, least = 1000000;
            foreach (int e in Enemies)
            {
                if (!Alive(e) || (Get(e, BattleUnit.Type) != enemyType && enemyType != -1)) continue;
                int strength = Get(e, BattleUnit.Troops) * Get(e, BattleUnit.Quality) * Get(e, BattleUnit.Morale)
                    * m.I16(Matchups + Get(e, BattleUnit.Type) * 10 + type * 2) / 10000;
                int others = Attackers(e) + SentAgainst(e);
                strength = others < 4 ? strength / (others + 1) : strength * 2;
                if (strength < least) (found, least) = (e, strength);
            }
            return found;
        }

        /// <summary>Original 0x439DE8.</summary>
        private int SentAgainst(int enemy) => Enumerable.Range(0, BattleUnit.Count).Count(u => m.I16(BattleTargets + u * 2) == enemy);

        /// <summary>Sends a unit against an enemy, original 0x43A160.</summary>
        private void Advance(int u, int target)
        {
            bool archers = Get(u, BattleUnit.Type) == UnitType.Archers;
            if (archers && Get(u, BattleUnit.Shots) > 0 && Distance(Place(u), Place(target)) < 3) ShootAll(u, target);
            else if (Distance(Place(u), Place(target)) == 1) ShootAndAttack(u, target);
            else if (IsClear(Place(u), Place(target))) Move(u, Place(target));
            else
            {
                (short, short) best = default;
                int nearest = 100;
                foreach ((short, short) at in Around(Place(target), archers ? 2 : 1))
                    if (IsReachable(Place(u), at) && Distance(at, Place(u)) < nearest) (best, nearest) = (at, Distance(at, Place(u)));
                if (nearest < 100) Move(u, best);
            }
        }

        /// <summary>Original 0x43A110.</summary>
        private void ShootAll(int u, int target)
        {
            do Shoot(u, target);
            while (Get(u, BattleUnit.Moves) != 0 && Get(u, BattleUnit.Shots) != 0 && Get(target, BattleUnit.Troops) != 0);
        }

        /// <summary>Shoots with all moves but one, then attacks, original 0x43A098.</summary>
        private void ShootAndAttack(int u, int target)
        {
            if (Get(u, BattleUnit.Shots) > 0)
            {
                do Shoot(u, target);
                while (Get(u, BattleUnit.Moves) != 1 && Get(u, BattleUnit.Shots) != 0 && Get(target, BattleUnit.Troops) != 0);
            }
            if (Alive(target)) Set(u, BattleUnit.Target, target);
        }

        /// <summary>
        /// Nothing stands on the straight line between two squares, not counting the last, original 0x439F00. False if they are the
        /// same.
        /// </summary>
        private bool IsClear((short X, short Y) from, (short X, short Y) to)
        {
            int dx = Math.Abs(to.X - from.X), dy = Math.Abs(to.Y - from.Y), stepX = Math.Sign(to.X - from.X), stepY = Math.Sign(to.Y - from.Y);
            if (dx == 0 && dy == 0) return false;
            if (Distance(from, to) == 1) return true;
            bool steep = dy > dx;
            if (steep) (dx, dy) = (dy, dx);
            int error = dy * 2 - dx, count = 1;
            (short x, short y) = from;
            do
            {
                for (; error >= 0; error -= dx * 2)
                {
                    if (steep) x += (short)stepX;
                    else y += (short)stepY;
                }
                if (steep) y += (short)stepY;
                else x += (short)stepX;
                error += dy * 2;
                if (this[(x, y)] != Empty) return false;
            }
            while (++count < dx);
            return true;
        }

        /// <summary>Original 0x43A058.</summary>
        private bool IsReachable((short X, short Y) from, (short X, short Y) to) => this[to] == Empty && IsClear(from, to);

        /// <summary>
        /// Units that can still move and have no target shoot at whom they can and attack a neighbour that is not too strong,
        /// original 0x43A544. The original goes on shooting without shots left, as long as the unit has moves.
        /// </summary>
        private void AttackNeighbours()
        {
            foreach (int u in Own)
            {
                if (!Alive(u) || Get(u, BattleUnit.Moves) <= 0 || Get(u, BattleUnit.Target) != -1) continue;
                if (Get(u, BattleUnit.Shots) > 0)
                {
                    int target = BestShot(u);
                    if (target > -1)
                    {
                        do Shoot(u, target);
                        while (Get(u, BattleUnit.Moves) != 0 && Get(target, BattleUnit.Troops) != 0 && (Get(u, BattleUnit.Shots) > 0 || !game.Fixed(Fixes.Shots)));
                    }
                }
                int found = -1, least = 100000000;
                foreach (int e in Enemies)
                {
                    if (!Alive(e) || Distance(Place(u), Place(e)) != 1) continue;
                    int strength = Strength(e, u);
                    strength -= Attackers(e) * strength;
                    if (strength * 2 / 3 < Strength(u, e) && strength < least) (found, least) = (e, strength);
                }
                Set(u, BattleUnit.Target, found);
            }
        }

        /// <summary>The enemy in range that loses the largest share, original 0x439D0C. Enemies that can shoot count for more.</summary>
        private int BestShot(int u)
        {
            int found = -1;
            short least = 20000;
            foreach (int e in Enemies)
            {
                if (!Alive(e) || Distance(Place(e), Place(u)) > TypeOf(u, UnitType.Range)) continue;
                short strength = VolleyStrength(u, e);
                if (Get(e, BattleUnit.Shots) > 0) strength += (short)(strength / 4);
                short volleys = (short)(Get(e, BattleUnit.Troops) / strength);
                if (volleys < least) (found, least) = (e, volleys);
            }
            return found;
        }

        /// <summary>
        /// Units without a target go where they can, original 0x43ABB4.
        /// </summary>
        private void MoveIdleUnits()
        {
            short left = Width - 1, right = 0;
            foreach (int e in Enemies)
                if (Alive(e)) (left, right) = (Math.Min(left, Get(e, BattleUnit.X)), Math.Max(right, Get(e, BattleUnit.X)));
            bool roomOnRight = Width - 1 - right >= left;
            foreach (int u in Own)
            {
                if (!Alive(u) || Get(u, BattleUnit.Moves) <= 0 || Get(u, BattleUnit.Target) != -1) continue;
                (short X, short Y)? to = FindWay(u);
                AskTakeOver();
                if (!Over && !Flag(BattleInterrupted) && to is { } at) Move(u, at);
            }
            if (Over || Flag(BattleInterrupted)) return;
            AttackNeighbours();
            foreach (int u in Own)
            {
                if (!Alive(u) || Get(u, BattleUnit.Target) != -1) continue;
                short moves = Get(u, BattleUnit.Moves), type = Get(u, BattleUnit.Type);
                if (moves == TypeOf(u, UnitType.Moves) || (moves == 1 && m.I16(BattleTurn) < 10 && type != 1)) GoAround(u, roomOnRight);
            }
            AttackNeighbours();
        }

        /// <summary>
        /// A way to the first enemy that has one, weakest first; archers look for the best to shoot at. Original 0x43A718.
        /// </summary>
        private (short X, short Y)? FindWay(int u)
        {
            bool shoots = Get(u, BattleUnit.Type) == UnitType.Archers && Get(u, BattleUnit.Shots) > 0;
            int[] enemies = [.. Enemies];
            int[] values = [.. enemies.Select(e => !Alive(e) ? 1000000 : shoots ? -VolleyStrength(u, e)
                : Get(e, BattleUnit.Troops) * Get(e, BattleUnit.Quality) * Get(e, BattleUnit.Morale) * Matchup(e, u) / 10000)];
            for (int i = 0; i < SideUnits - 1; i++)
            {
                int least = i;
                for (int j = i + 1; j < SideUnits; j++) if (values[j] < values[least]) least = j;
                (values[i], values[least]) = (values[least], values[i]);
                (enemies[i], enemies[least]) = (enemies[least], enemies[i]);
            }
            for (int i = 0; i < SideUnits && values[i] <= 999999; i++)
            {
                if (IsClear(Place(u), Place(enemies[i]))) return Place(enemies[i]);
                (short, short)? found = null;
                int nearest = 100;
                foreach ((short, short) at in Around(Place(enemies[i]), shoots ? 2 : 1))
                    if (this[at] == Empty && Distance(at, Place(u)) < nearest && IsReachable(Place(u), at)) (found, nearest) = (at, Distance(at, Place(u)));
                if (found is not null) return found;
            }
            return null;
        }

        /// <summary>Moves sideways, most often towards the side where the enemy leaves less room, and to where most enemies are, original 0x43AA60.</summary>
        private void GoAround(int u, bool roomOnRight)
        {
            int moves = Get(u, BattleUnit.Moves), sideways = roomOnRight ? -1 : 1;
            if (game.Random(3) == 0) sideways = -sideways;
            int below = Enemies.Where(Alive).Sum(e => Get(u, BattleUnit.Y) < Get(e, BattleUnit.Y) ? 1 : -1);
            (short x, short y) = Place(u);
            (short X, short Y) ahead = Inside(x + moves * sideways, y + moves * (below < 1 ? -1 : 1)), beside = (ahead.X, y);
            if (IsReachable((x, y), ahead)) Move(u, ahead);
            else if (IsReachable((x, y), beside)) Move(u, beside);
        }
    }
}
