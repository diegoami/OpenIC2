using OpenIC2.Engine;

namespace OpenIC2.Strategy;

/// <summary>
/// A general for the player's army on the battle map. It sees the map as a player does and gives its orders as clicks. The third version tries several
/// plans through the enemy's next turn, on a copy of the game in which all chances come out in the middle, and then follows the best one.
/// Enemy units' quality and morale are guessed, as the original does not tell them. Their shots can be counted, as every one is shown.
/// </summary>
/// <param name="exact">Reads the game's own numbers instead, as the first trials did.</param>
/// <param name="fixes">The game's, so that its plans are tried by the same rules.</param>
public sealed class Focus(GameMemory m, bool third, bool exact = false, Func<Fixes>? fixes = null)
{
    private const int Width = Game.Battle.Width, Height = Game.Battle.Height, HomeRows = 3, Side = Army.UnitCount;

    private enum Manoeuvre { Concentrate, Hold, Screen, Assault }
    private sealed record Plan(Manoeuvre Mode, int? Target = null);
    private sealed record Piece(int Slot, bool Own, int Type, int X, int Y, int Troops, int Quality, int Morale, int Moves, int Shots);
    private enum Verb { Place, Move, Shoot, Attack }

    private readonly double[] morale = new double[BattleUnit.Count];
    private readonly int[] men = new int[BattleUnit.Count];
    private readonly GameMemory copy = new();

    public int Orders { get; private set; }

    /// <summary>Told of every click on the real battle map, for a record that can be played again. The last argument is for the right button.</summary>
    public Action<int, int, bool>? Clicked { get; set; }

    /// <summary>Told when it ends its turn in a battle.</summary>
    public Action? TurnEnds { get; set; }

    /// <summary>Clicks without effect. The original's map can lose a unit, or have two on one square, and then a click finds nobody or another.</summary>
    public int Lost { get; private set; }

    /// <summary>Plays the player's turn in a battle, up to its end.</summary>
    /// <param name="over">Whether the battle has ended.</param>
    /// <param name="ordered">After every order, for a window to show it.</param>
    public void PlayTurn(Game.Battle battle, Func<bool> over, Action ordered)
    {
        bool placing = m.U8(Addresses.BattleFlag) == 0, attacking = m.I16(Addresses.BattleSide) == 0;
        if (placing) Array.Clear(men);
        Plan? plan = null;
        if (third && !placing) plan = Plans(Board(m)).MaxBy(p => Judge(p, attacking));
        Lead(battle, m, plan, placing, attacking, over, guess: true, () =>
        {
            Orders++;
            ordered();
        }, () => Lost++);
        if (over()) return;
        TurnEnds?.Invoke();
        battle.EndTurn();
    }

    private void Lead(Game.Battle battle, GameMemory on, Plan? plan, bool placing, bool attacking, Func<bool> over, bool guess, Action ordered, Action lost)
    {
        var stuck = new HashSet<int>();
        Play(plan, placing, attacking, on.I16(Addresses.BattleTurn), () => over() ? [] : [.. Board(on, guess).Select(p => stuck.Contains(p.Slot) ? p with { Moves = 0 } : p)], (verb, unit, x, y) =>
        {
            if (over()) return;
            byte[] before = Units();
            Click(unit, false);
            if (verb is Verb.Place or Verb.Move) ClickAt(x, y, false);
            else Click(x, verb == Verb.Shoot);
            ordered();
            if (over() || !Units().SequenceEqual(before)) return;
            lost();
            stuck.Add(unit);            // it would try the same for ever
        });

        byte[] Units() => on.At(BattleUnit.At(0), BattleUnit.At(BattleUnit.Count) - BattleUnit.At(0)).ToArray();
        void Click(int unit, bool rightButton) => ClickAt(on.I16(BattleUnit.At(unit) + BattleUnit.X), on.I16(BattleUnit.At(unit) + BattleUnit.Y), rightButton);
        void ClickAt(int x, int y, bool rightButton)
        {
            if (guess) Clicked?.Invoke(x, y, rightButton);
            battle.Click(x, y, rightButton);
        }
    }

    // ---- What it sees

    private List<Piece> Board(GameMemory on, bool guess = true)
    {
        int side = on.I16(Addresses.BattleSide);
        if (guess) Watch();
        List<Piece> pieces = [];
        for (int i = 0; i < BattleUnit.Count; i++)
        {
            int u = BattleUnit.At(i), quality = on.I16(u + BattleUnit.Quality), spirit = on.I16(u + BattleUnit.Morale);
            if (on.I16(u + BattleUnit.Troops) <= 0) continue;
            if (guess && !exact) (quality, spirit) = Guess(i, i / Side == side, quality, spirit);
            pieces.Add(new(i, i / Side == side, on.I16(u + BattleUnit.Type), on.I16(u + BattleUnit.X), on.I16(u + BattleUnit.Y), on.I16(u + BattleUnit.Troops), quality, spirit,
                on.I16(u + BattleUnit.Moves), on.I16(u + BattleUnit.Shots)));
        }
        return pieces;
    }

    /// <summary>Of its own units' morale a player reads one of the original's words, each for eight values.</summary>
    private (int Quality, int Morale) Guess(int unit, bool own, int quality, int spirit) =>
        own ? (quality, (Math.Max(27, spirit) - 27) / 8 * 8 + 31) : (PlayerSeat.Guess.Quality, (int)morale[unit]);

    /// <summary>A guess at every unit's morale from what can be seen: it falls with the men lost, and with every unit of its army that runs.</summary>
    private void Watch()
    {
        var fled = new int[2];
        for (int i = 0; i < men.Length; i++)
        {
            int now = m.I16(BattleUnit.At(i) + BattleUnit.Troops);
            if (men[i] == 0 && now > 0) (men[i], morale[i]) = (now, PlayerSeat.Guess.Morale + 2 * PlayerSeat.Guess.Quality);
            else if (men[i] > 0 && now <= 0) (men[i], fled[i / Side]) = (-1, fled[i / Side] + 1);
            else if (men[i] > now && now > 0) (men[i], morale[i]) = (now, morale[i] - 20.0 * (men[i] - now) / men[i]);
        }
        for (int i = 0; i < men.Length; i++) morale[i] = Math.Max(28, morale[i] - 6 * fled[i / Side]);
    }

    // ---- Trying a plan

    /// <summary>What a plan leads to by the end of the enemy's next turn.</summary>
    private double Judge(Plan? plan, bool attacking)
    {
        m.Image.CopyTo(copy.Image);
        int side = attacking ? 0 : 1;
        for (int i = 0; i < BattleUnit.Count && !exact; i++)
        {
            int u = BattleUnit.At(i);
            (int quality, int spirit) = Guess(i, i / Side == side, copy.I16(u + BattleUnit.Quality), copy.I16(u + BattleUnit.Morale));
            copy.SetI16(u + BattleUnit.Quality, quality);
            copy.SetI16(u + BattleUnit.Morale, spirit);
        }
        var end = new Unseen();
        Game.Battle battle = new Game(copy, end) { Fixes = fixes?.Invoke() ?? Fixes.None, Chance = limit => limit / 2 }.BattleMap();
        Lead(battle, copy, plan, false, attacking, () => end.Over, guess: false, () => { }, () => { });
        if (!end.Over) battle.EndTurn();

        double score = 0;
        bool left = false;
        for (int i = 0; i < BattleUnit.Count; i++)
        {
            int u = BattleUnit.At(i), troops = copy.I16(u + BattleUnit.Troops);
            if (troops <= 0) continue;
            // Troops count first, with a premium for quality and morale.
            double value = troops * (1 + (copy.I16(u + BattleUnit.Quality) * 10 + copy.I16(u + BattleUnit.Morale)) / 160.0);
            score += i / Side == side ? 1.25 * value : -value;
            left |= i / Side == side;
        }
        return end.Over ? score + (left ? 1e7 : -1e7) : score;
    }

    private sealed class Unseen : IGameEvents
    {
        public bool Over { get; private set; }
        public void BattleEnds() => Over = true;
        public void PlaySound(int number) { }
        public void NationEnabled(int nation) { }
        public void NationDisabled(int nation) { }
        public void RefreshWindows() { }
        public void HumanLeaderFalls(int nation) { }
        public void TurnStarts() { }
        public void StartBattle() { }
        public void Pause(int tenths) { }
        public void BattleTurnEnds() { }
        public bool TakeOver() => false;
        public void Refuse(string message) { }
        public bool Confirm(string question) => true;
    }

    private IEnumerable<Plan?> Plans(List<Piece> board)
    {
        yield return null;              // wins ties, including quiet approaches
        Piece[] own = [.. board.Where(p => p.Own)];
        int Support(Piece target) => own.Count(u => Distance(u, target) <= u.Moves + (u.Shots > 0 ? m.I16(UnitType.At(u.Type) + UnitType.Range) - 1 : 0));
        foreach (Piece target in board.Where(p => !p.Own).Select(p => (Piece: p, Count: Support(p))).Where(t => t.Count > 0).OrderByDescending(t => Math.Min(4, t.Count))
            .ThenBy(t => t.Piece.Troops).Take(3).Select(t => t.Piece)) yield return new Plan(Manoeuvre.Concentrate, target.Slot);
        yield return new Plan(Manoeuvre.Assault);
        if (m.I16(Addresses.BattleTurn) >= 20) yield break;
        yield return new Plan(Manoeuvre.Hold);
        yield return new Plan(Manoeuvre.Screen);
    }

    // ---- The orders of a turn. This part is Focus 2, with a plan or without.

    private static int Gap(int x, int y, Piece p) => Math.Max(Math.Abs(p.X - x), Math.Abs(p.Y - y));
    private static int Distance(Piece a, Piece b) => Gap(a.X, a.Y, b);
    private static bool Bow(Piece u) => u.Type == UnitType.Archers;
    private static bool Armoured(Piece u) => u.Type is 1 or 4;
    private static bool Mounted(Piece u) => u.Type is 3 or 4;
    private static double Strength(Piece u) => u.Troops * (10.0 * u.Quality + u.Morale);

    /// <summary>Finishing a rout comes first, because each one cuts the morale of the whole army.</summary>
    private static double Fragility(Piece u) => (u.Morale <= 40 ? 2.0 : 1.0) / u.Troops;
    private static double Vulnerability(Piece u) => u.Type switch { 1 => 2, 4 => 4, 3 => 15, _ => 18 };

    private static IEnumerable<(int X, int Y)> Steps(Piece u, List<Piece> board)
    {
        for (int x = Math.Max(0, u.X - 1); x <= Math.Min(Width - 1, u.X + 1); x++)
            for (int y = Math.Max(0, u.Y - 1); y <= Math.Min(Height - 1, u.Y + 1); y++)
                if (!board.Any(a => Gap(x, y, a) == 0)) yield return (x, y);
    }

    private static void Play(Plan? plan, bool placing, bool attacking, int clock, Func<List<Piece>> read, Action<Verb, int, int, int> send)
    {
        List<Piece> start = read();
        Piece[] own = [.. start.Where(u => u.Own)];
        if (placing)
        {
            Deploy(own, attacking, read, send);
            return;
        }

        // Shots and moves come first, and attacks after the last shot, so that no attack goes to an enemy who has run.
        var reserved = new Dictionary<int, int>();
        Piece[] opposition = [.. start.Where(v => !v.Own)];
        bool superior = own.Sum(a => a.Troops) > opposition.Sum(v => v.Troops), press = superior && own.Length >= opposition.Length, hold = !press && !attacking;
        // An assault opens lanes with the strongest units before the reserves follow.
        bool assault = plan?.Mode == Manoeuvre.Assault;
        foreach (Piece unit in assault ? own.OrderByDescending(Strength) : own.OrderByDescending(Bow).ThenBy(u => u.Moves).ThenByDescending(Strength))
            while (Act(unit.Slot)) { }

        List<Piece> last = read();
        List<Piece> free = [.. last.Where(u => u.Own && u.Moves > 0)];
        // A fourth attacker still makes every exchange better, a fifth does not.
        foreach (Piece enemy in last.Where(u => !u.Own).ToArray().OrderByDescending(v => Math.Min(4, free.Count(a => Distance(a, v) == 1)))
            .ThenByDescending(v => v.Slot == plan?.Target).ThenByDescending(Fragility))
        {
            List<Piece> group = [.. free.Where(a => Distance(a, enemy) == 1).OrderByDescending(Strength).Take(4)];
            foreach (Piece u in group)
            {
                if (group.Count == 1 && clock < 20 && !Armoured(u) && (Armoured(enemy) || Strength(u) * 2 < Strength(enemy))) continue;
                send(Verb.Attack, u.Slot, enemy.Slot, 0);
                free.Remove(u);
            }
        }

        // One order of a unit, or false if it has done its part.
        bool Act(int slot)
        {
            List<Piece> board = read();
            Piece? u = board.FirstOrDefault(a => a.Slot == slot);
            Piece[] foes = [.. board.Where(v => !v.Own)];
            if (u is null || u.Moves <= 0 || foes.Length == 0) return false;

            bool archer = Bow(u) && u.Shots > 0;
            int range = archer ? 2 : 1;
            int Support(Piece v) => own.Count(a => Distance(a, v) <= a.Moves);
            int Allies(Piece v) => reserved.GetValueOrDefault(v.Slot);
            int Exposure(int x, int y) => foes.Count(v => Gap(x, y, v) == 1);
            int adjacent = Exposure(u.X, u.Y);
            // Exposed units go behind stronger neighbours. Only fewer contacts than before will do, or a unit could go to and fro.
            if (plan?.Mode == Manoeuvre.Screen && adjacent > 0 && (!Armoured(u) || adjacent > 1 || u.Morale < 45)
                && Steps(u, board).Where(c => Exposure(c.X, c.Y) < adjacent).OrderBy(c => Exposure(c.X, c.Y))
                    .ThenByDescending(c => board.Count(a => a.Own && Armoured(a) && Gap(c.X, c.Y, a) == 1)).Select(c => ((int X, int Y)?)c).FirstOrDefault() is { } cover)
            {
                send(Verb.Move, u.Slot, cover.X, cover.Y);
                return true;
            }
            // Archers leave a fight if they can shoot from behind others.
            if (archer && adjacent > 0 && u.Moves > 1 && (press || u.Morale <= 45)
                && Steps(u, board).Where(c => Exposure(c.X, c.Y) == 0 && foes.Any(v => Gap(c.X, c.Y, v) == 2))
                    .OrderByDescending(c => board.Count(a => a.Own && Gap(c.X, c.Y, a) == 1)).Select(c => ((int X, int Y)?)c).FirstOrDefault() is { } escape)
            {
                send(Verb.Move, u.Slot, escape.X, escape.Y);
                return true;
            }

            Piece? shot = foes.Where(v => u.Shots > 0 && Distance(u, v) <= range)
                .MaxBy(v => Vulnerability(v) * Fragility(v) * (v.Slot == plan?.Target ? 3 : 1) * (Distance(u, v) < range ? 2 : 1));
            if (shot is not null && (archer || u.Moves > 1 || Armoured(shot)) && !(assault && !archer && u.Moves == 1 && Support(shot) >= 2))
            {
                send(Verb.Shoot, u.Slot, shot.Slot, 0);
                return true;
            }

            // In defence the enemy may come first.
            if (!assault && plan?.Target is null && hold && clock < 14 && foes.Min(v => Distance(u, v)) > 3) return false;
            Piece target = foes.OrderByDescending(v => Distance(u, v) < u.Moves + range)
                .ThenByDescending(v => v.Slot == plan?.Target && Allies(v) < 4)
                .ThenByDescending(v => Allies(v) is > 0 and < 4)
                .ThenByDescending(v => Mounted(u) && !Armoured(v) && (press || Support(v) >= 2))
                .ThenByDescending(v => Math.Min(4, Support(v)))
                .ThenBy(v => Distance(u, v)).ThenByDescending(Fragility).First();
            int gap = Distance(u, target);
            if (gap <= range)
            {
                reserved[target.Slot] = Allies(target) + 1;
                return false;
            }

            // The army closes in together, and does not spend its last move on an exposed step.
            if (plan?.Mode is Manoeuvre.Hold or Manoeuvre.Screen) return false;
            if (!assault && target.Slot != plan?.Target && clock < 20 && gap >= u.Moves + range && (!press || gap <= 3)) return false;
            if (!assault && Mounted(u) && gap > 3 && Support(target) < 2 && clock < 20 && !superior) return false;
            (int X, int Y)[] cells = [.. Steps(u, board).Where(c => Gap(c.X, c.Y, target) < gap).OrderBy(c => Exposure(c.X, c.Y))
                .ThenBy(c => Math.Abs(c.X - target.X) + Math.Abs(c.Y - target.Y))];
            if (cells.Length == 0 || (archer && adjacent == 0 && Exposure(cells[0].X, cells[0].Y) > 0 && clock < 20)) return false;
            send(Verb.Move, u.Slot, cells[0].X, cells[0].Y);
            return true;
        }
    }

    /// <summary>A short front, archers behind it and cavalry in the middle row.</summary>
    private static void Deploy(Piece[] own, bool attacking, Func<List<Piece>> read, Action<Verb, int, int, int> send)
    {
        int Depth(int y) => attacking ? y : Height - 1 - y;
        foreach (Piece u in own.OrderByDescending(Armoured).ThenByDescending(Strength))
        {
            List<Piece> occupied = read();
            int row = Bow(u) ? 0 : Mounted(u) ? 1 : HomeRows - 1;
            var cells = from x in Enumerable.Range(0, Width)
                        from y in Enumerable.Range(0, Height)
                        where Depth(y) < HomeRows && !occupied.Any(a => a.Slot != u.Slot && Gap(x, y, a) == 0)
                        orderby 3 * Math.Abs(row - Depth(y)) + Math.Abs(x - (own.Length < 9 ? 1 : 3))
                        select (x, y);
            var cell = cells.First();
            if (cell != (u.X, u.Y)) send(Verb.Place, u.Slot, cell.x, cell.y);
        }
    }
}
