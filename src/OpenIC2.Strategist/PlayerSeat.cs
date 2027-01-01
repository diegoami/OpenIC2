using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using OpenIC2.Engine;

namespace OpenIC2.Strategy;

/// <summary>Where the strategist plays: the program's window, or nothing to look at.</summary>
public interface IStage
{
    /// <summary>Before every order. An exception from here stops the strategist.</summary>
    void BeforeOrder();

    /// <summary>An army, fleet or city of the player has been chosen for an order.</summary>
    void Chosen(int x, int y);

    /// <summary>Ends the player's turn. Returns when it is the player's turn again, or the game is over.</summary>
    void EndTurn();

    /// <summary>Fights the battles that the last order has opened, to their end.</summary>
    void Fight();

    /// <summary>The game has gone back to before the last order, because the original would have crashed. A battle that was open is gone.</summary>
    void WentBack();
}

/// <summary>
/// One human player's place in OpenIC2, as the strategist reads and orders it. It changes the game only through what a player has: clicks on the
/// map and the original's dialogs. It reads what the original shows, and a city's strength, which a player has to work out. Where the original shows
/// a word for a number, it reads the middle of what the word stands for. What the original does not tell of others it guesses, see <see cref="Guess"/>.
/// </summary>
public sealed class PlayerSeat : IStrategistReads
{
    private static readonly string[] Types = ["light_infantry", "heavy_infantry", "archers", "light_cavalry", "heavy_cavalry"];
    private readonly GameMemory m;
    private readonly Game game, scout;
    private readonly IStage stage;
    private readonly string[] nations, cities;
    private readonly Dictionary<string, int> cityNumbers = [];
    private readonly MapSelection s;
    private List<string> armyIds = [], fleetIds = [];
    private int named, version;
    private string? refusal;
    private bool answered;

    /// <param name="selection">What is chosen on the player's map.</param>
    public PlayerSeat(GameMemory m, Game game, int nation, MapSelection selection, IStage stage)
    {
        (this.m, this.game, Me, s, this.stage) = (m, game, nation, selection, stage);
        scout = new Game(m, new NoGameEvents());
        nations = [.. Enumerable.Range(0, Addresses.NationCount).Select(n => Text(Nation.At(n), 11).ToLowerInvariant())];
        cities = new string[City.Count];
        for (int c = 0; c < City.Count; c++)
        {
            string name = Text(City.At(c), 14).Trim().ToLowerInvariant().Replace(' ', '-').Replace(',', '-').Replace(':', '-');
            if (!cityNumbers.TryAdd(name, c)) cityNumbers.Add(name += "-" + c, c);
            cities[c] = name;
        }
        Renumber(() => { });
    }

    public int Me { get; }
    public string NationId => nations[Me];
    public GameMemory Memory => m;
    /// <summary>The player no longer leads the nation.</summary>
    public bool Over => m.U8(Nation.At(Me) + Nation.Human) == 0;
    public int Faults { get; private set; }
    public int Battles { get; private set; }
    public int BattlesWon { get; private set; }
    public SortedDictionary<string, int> Refused { get; } = [];
    public int Turn => (270 - m.I16(Addresses.Year)) * 24 + m.I16(Addresses.Season) * 6 + (m.I16(Addresses.Week) - 1) / 2;
    public int Holds(int nation) => Enumerable.Range(0, City.Count).Count(c => m.I16(City.At(c) + City.Owner) == nation);

    private string Text(int address, int longest) =>
        Encoding.Latin1.GetString([.. Enumerable.Range(0, longest).Select(i => m.U8(address + i)).TakeWhile(b => b != 0)]);

    private static int Square(int x, int y) => Addresses.Map + x * Addresses.MapColumnBytes + y * 2;

    private short A(int army, int field) => m.I16(Army.At(army) + field);
    private short F(int fleet, int field) => m.I16(Fleet.At(fleet) + field);

    // ---- Who is who: the original keeps armies and fleets by number, and fills gaps between turns.

    private sealed record Mark(string Id, int Owner, int X, int Y, bool Hidden, string First);

    private Mark ArmyMark(int a, string id) => new(id, A(a, Army.Owner), A(a, Army.X), A(a, Army.Y), A(a, Army.Cell) < 0, Text(Army.UnitAt(a, 0) + Unit.Name, 24));

    private Mark FleetMark(int f, string id) => F(f, Fleet.Countdown) >= 0
        ? new(id, F(f, Fleet.Owner), -1, F(f, Fleet.Condition), true, F(f, Fleet.Ships).ToString())
        : new(id, F(f, Fleet.Owner), F(f, Fleet.X), F(f, Fleet.Y), false, F(f, Fleet.Ships).ToString());

    /// <summary>Keeps this seat's unit names in step while another seat acts.</summary>
    public void TrackForeignTurn(Action turn) => Renumber(turn);

    private void Renumber(Action turn)
    {
        List<Mark> armies = [.. armyIds.Select((id, a) => ArmyMark(a, id)).Where(k => k.Owner >= 0)], fleets = [.. fleetIds.Select((id, f) => FleetMark(f, id)).Where(k => k.Owner >= 0)];
        turn();
        armyIds = Match(armies, m.I16(Addresses.ArmyCount), a => ArmyMark(a, ""), "army-");
        fleetIds = Match(fleets, m.I16(Addresses.FleetCount), f => FleetMark(f, ""), "fleet-");
    }

    private List<string> Match(List<Mark> before, int count, Func<int, Mark> now, string prefix)
    {
        var found = new string?[count];
        var marks = Enumerable.Range(0, count).Select(now).ToArray();
        for (int pass = 0; pass < 3; pass++)
            for (int i = 0; i < count; i++)
            {
                Mark k = marks[i];
                if (found[i] is not null || k.Owner < 0) continue;
                Mark? old = before.Where(b => b.Owner == k.Owner && (pass == 0 ? b with { Id = "", First = k.First } == k : pass == 1 ? b.First == k.First : b.First == k.First && b.Hidden))
                    .OrderBy(b => Math.Max(Math.Abs(b.X - k.X), Math.Abs(b.Y - k.Y))).FirstOrDefault();
                if (old is null) continue;
                found[i] = old.Id;
                before.Remove(old);
            }
        return [.. found.Select(id => id ?? prefix + ++named)];
    }

    /// <summary>New armies and fleets of this turn come last.</summary>
    private void Name(string? wanted)
    {
        while (armyIds.Count < m.I16(Addresses.ArmyCount)) armyIds.Add(Take());
        while (fleetIds.Count < m.I16(Addresses.FleetCount)) fleetIds.Add(Take());
        string Take()
        {
            string id = wanted ?? "army-" + ++named;
            wanted = null;
            return id;
        }
    }

    private int ArmyOf(string id) => armyIds.IndexOf(id) is var a && a >= 0 && A(a, Army.Owner) >= 0 ? a : throw new KeyNotFoundException($"no army {id}");
    private int FleetOf(string id) => fleetIds.IndexOf(id) is var f && f >= 0 && F(f, Fleet.Owner) >= 0 ? f : throw new KeyNotFoundException($"no fleet {id}");

    // ---- Reading

    public CampaignStatusView Status(string token)
    {
        int offering = m.I16(Addresses.PendingOffer), relation = m.I16(Addresses.PendingOffer + 2);
        List<DecisionView> open = offering > -1 && !answered && m.I16(Nation.At(Me) + Nation.Relations + offering * 2) != relation
            ? [new("diplomatic_offer", nations[offering], $"{nations[offering]} proposes {(relation == Relation.Trade ? "trade" : "alliance")}.")] : [];
        return new(new(Turn), new(m.I32(Nation.At(Me) + Nation.Treasury), Unity, Holds(Me)), open);
    }

    public MapView Map(string token, int x, int y, int width, int height)
    {
        var under = new Dictionary<(int, int), int>();
        for (int a = 0; a < m.I16(Addresses.ArmyCount); a++) if (A(a, Army.Owner) >= 0 && A(a, Army.Cell) >= 0) under[(A(a, Army.X), A(a, Army.Y))] = A(a, Army.Cell);
        for (int f = 0; f < m.I16(Addresses.FleetCount); f++) if (F(f, Fleet.Owner) >= 0 && F(f, Fleet.Countdown) < 0) under[(F(f, Fleet.X), F(f, Fleet.Y))] = F(f, Fleet.Cell);
        var rows = Enumerable.Range(0, Addresses.MapHeight).Select(row => string.Concat(Enumerable.Range(0, Addresses.MapWidth).Select(column =>
        {
            int code = under.TryGetValue((column, row), out int c) ? c : m.I16(Square(column, row));
            if (code == 0 || code == 1) return '~';         // storms move, so they are no part of the map
            return !MapCode.IsLand(code) ? '.' : m.I16(Addresses.MoveCosts + code * 14) switch { <= 1 => '.', 2 => '"', _ => '^' };
        }))).ToArray();
        return new(0, 0, Addresses.MapWidth, Addresses.MapHeight, Addresses.MapWidth, Addresses.MapHeight, rows, ["~ sea", ". plain", "\" forest", "^ mountains"]);
    }

    private NationRow Row(int n) => new(nations[n], m.I16(Nation.At(n) + Nation.Unity) <= 0, Holds(n), n == Me || Exact ? m.I32(Nation.At(n) + Nation.Treasury) : 0, UnityOf(n),
        n == Me ? null : m.I16(Nation.At(Me) + Nation.Relations + n * 2) switch { Relation.Peace => "peace", Relation.Trade => "trade", Relation.Alliance => "alliance", Relation.War => "war", _ => "cooling" })
    {
        // The nation information window lists all of a nation’s wars.
        AtWar = Enumerable.Range(0, Addresses.NationCount).Any(other =>
            m.I16(Nation.At(n) + Nation.Relations + other * 2) == Relation.War),
    };

    public IReadOnlyList<NationRow> Nations(string token) => [.. Enumerable.Range(0, Addresses.NationCount).Select(Row)];

    NationView? IStrategistReads.Nation(string token, string nationId)
    {
        int n = Nation.At(Me);
        int[] sheet = [.. game.BalanceSheet().Select(t => int.Parse(t.Replace(" ", ""), NumberStyles.AllowLeadingSign | NumberStyles.AllowThousands, CultureInfo.InvariantCulture))];
        List<TrainingView> training = [];
        for (int i = 0; i < Nation.RecruitCount; i++)
        {
            int r = Nation.RecruitAt(Me, i);
            if (m.I16(r + Recruit.Troops) > 0)
                training.Add(new(i, Types[m.I16(r + Recruit.Type)], m.I16(r + Recruit.Troops), m.I16(r + Recruit.State), cities[m.I16(r + Recruit.City)], 16, m.I16(r + Recruit.State) > 15));
        }
        List<MercenaryView> offers = [];
        for (int i = 0; i < Addresses.MercenaryCount; i++)
        {
            int u = Addresses.Mercenaries + i * Addresses.MercenaryBytes;
            if (m.I16(u + 8) > 0) offers.Add(new(i, m.I16(u), m.I16(u + 2), Types[m.I16(u + 6)], m.I16(u + 8), m.I16(u + 10)));
        }
        short capital = m.I16(n + Nation.Capital);
        return new(Row(Me), m.I16(n + Nation.Tax), capital < 0 ? null : cities[capital], sheet[0], sheet[1], sheet[2], sheet[4], sheet[5], sheet[6], sheet[7], sheet[8],
            Math.Min(20000, m.I32(n + Nation.Wealth) / 500), training, offers);
    }

    // ---- What a player sees. With exact sight, as in the first trial, the strategist reads the game's own numbers instead.

    /// <summary>What a player has to guess about others' armies: the usual values in games among computer nations.</summary>
    public static class Guess
    {
        public const int Morale = 68, Quality = 6, CitySupplies = 10;
        public static readonly int[] UnitSize = [8800, 3700, 2100, 4000, 1450];
    }

    public bool Exact { get; init; }

    private int Band(int value, int from, int width) => Exact || value <= 0 ? value : (value - from) / width * width + from + width / 2;
    private int UnityOf(int n) => Band(m.I16(Nation.At(n) + Nation.Unity), 0, 100);
    public int Unity => UnityOf(Me);
    /// <summary>In percent, as the original shows it for the player's own nation.</summary>
    public int Mobilized => m.I16(Nation.At(Me) + Nation.Mobilization);
    private bool Hidden(int a) => !Exact && A(a, Army.Owner) != Me;
    private int MoraleOf(int a) => Hidden(a) ? Guess.Morale : Band(A(a, Army.Morale), 51, 4);

    /// <summary>The units of an army. Of others the original shows only how many men of each type there are.</summary>
    private List<UnitView> UnitsOf(int a)
    {
        List<UnitView> all = [.. Units(a).Select(u => Army.UnitAt(a, u)).Select(u => new UnitView(Types[m.I16(u + Unit.Type)], m.I16(u + Unit.Troops), m.I16(u + Unit.Quality), m.I16(u + Unit.Label) != 0))];
        if (!Hidden(a)) return all;
        return [.. Types.SelectMany((type, k) =>
        {
            int men = all.Where(u => u.UnitTypeId == type).Sum(u => u.Troops), count = Math.Min(men, Math.Max(1, (men + Guess.UnitSize[k] / 2) / Guess.UnitSize[k]));
            return Enumerable.Range(0, count).Select(i => new UnitView(type, men / count, Guess.Quality, false));
        }).Take(Army.UnitCount)];
    }

    private IEnumerable<int> Units(int a) => Enumerable.Range(0, Army.UnitCount).Where(u => m.I16(Army.UnitAt(a, u) + Unit.Troops) > 0);
    private int Troops(int a) => Units(a).Sum(u => (int)m.I16(Army.UnitAt(a, u) + Unit.Troops));

    public IReadOnlyList<ArmyRow> Armies(string token, string? nationId)
    {
        List<ArmyRow> rows = [];
        for (int a = 0; a < m.I16(Addresses.ArmyCount); a++)
        {
            if (A(a, Army.Owner) < 0) continue;
            int field = 0, siege = 0, number = a;
            foreach (int u in Units(a))
            {
                int unit = Army.UnitAt(number, u), type = m.I16(unit + Unit.Type), troops = m.I16(unit + Unit.Troops);
                field += m.I16(UnitType.At(type) + UnitType.FieldStrength) * troops / 100;
                siege += troops * (type == UnitType.Archers ? 3 : 1);
            }
            int morale = MoraleOf(a);
            bool hidden = Hidden(a);
            rows.Add(new(armyIds[a], nations[A(a, Army.Owner)], A(a, Army.X), A(a, Army.Y), hidden ? 0 : A(a, Army.Moves), morale, Troops(a), UnitsOf(a).Count, hidden ? 0 : A(a, Army.Supplies), hidden ? 0 : A(a, Army.Money),
                A(a, Army.Cell) < 0, field / 80 * morale, siege / 80 * morale));
        }
        return [.. rows.OrderBy(r => r.Nation, StringComparer.Ordinal).ThenBy(r => r.Id, StringComparer.Ordinal)];
    }

    public IReadOnlyList<FleetRow> Fleets(string token, string? nationId)
    {
        List<FleetRow> rows = [];
        for (int f = 0; f < m.I16(Addresses.FleetCount); f++)
        {
            if (F(f, Fleet.Owner) != Me) continue;
            bool building = F(f, Fleet.Countdown) >= 0;
            int yard = building ? City.At(F(f, Fleet.Condition)) : 0;
            rows.Add(new(fleetIds[f], NationId, building ? m.I16(yard + City.X) : F(f, Fleet.X), building ? m.I16(yard + City.Y) : F(f, Fleet.Y), building ? 0 : F(f, Fleet.Moves), F(f, Fleet.Ships),
                building ? 100 : F(f, Fleet.Condition), building ? 0 : F(f, Fleet.Supplies), building ? 0 : F(f, Fleet.Money), building, F(f, Fleet.Army) is >= 0 and var aboard && aboard < armyIds.Count ? armyIds[aboard] : null));
        }
        return rows;
    }

    public CityTable CityTable(string token, CityQuery query)
    {
        var capitals = Enumerable.Range(0, Addresses.NationCount).Select(n => (int)m.I16(Nation.At(n) + Nation.Capital)).ToHashSet();
        var recruits = new int[City.Count];
        for (int n = 0; n < Addresses.NationCount; n++)
            for (int i = 0; i < Nation.RecruitCount; i++)
            {
                int r = Nation.RecruitAt(n, i), c = m.I16(r + Recruit.City);
                if (c is >= 0 and < City.Count && m.I16(City.At(c) + City.Owner) == n) recruits[c] += m.I16(r + Recruit.Troops) / 2;
            }
        return new(++version, [.. Enumerable.Range(0, City.Count).Select(c =>
        {
            int at = City.At(c), owner = m.I16(at + City.Owner), fort = m.I16(at + City.Fort), loyalty = Band(m.I16(at + City.Loyalty), 0, 10), people = m.I16(at + City.Population);
            bool capital = capitals.Contains(c);
            int strength = loyalty * 150 + (fort > 100 ? fort % 100 : fort) * 250 + people * 200;
            if (capital && loyalty > 59) strength = strength * 5 / 3;
            if (owner != m.I16(at + City.Allegiance)) strength = strength * 4 / 5;
            strength += recruits[c];
            if (m.I16(at + City.Allegiance) == Me && owner != Me) strength = strength * 9 / 10;
            return string.Create(CultureInfo.InvariantCulture, $"{cities[c]},{nations[owner]},{m.I16(at + City.X)},{m.I16(at + City.Y)},{people},{fort},{loyalty},{(owner == Me || Exact ? m.I16(at + City.Supplies) : Guess.CitySupplies)},0,{strength},{(capital ? 1 : 0)}");
        })]);
    }

    public ForceView? Force(string token, string unitId)
    {
        if (armyIds.IndexOf(unitId) is var a && (a < 0 || A(a, Army.Owner) < 0)) return null;
        return new(MoraleOf(a), Hidden(a) ? null : A(a, Army.Moves), UnitsOf(a));
    }

    /// <summary>Where a click could bring it now: the walk is made with the original's rules and taken back.</summary>
    public PlanResult<MovesView> Moves(string token, string unitId, bool compact = false)
    {
        bool army = armyIds.Contains(unitId);
        int number = army ? ArmyOf(unitId) : FleetOf(unitId), record = army ? Army.At(number) : Fleet.At(number);
        (int movesAt, int cellAt, int bytes) = army ? (Army.Moves, Army.Cell, 16) : (Fleet.Moves, Fleet.Cell, Addresses.FleetBytes);
        int passenger = army ? -1 : F(number, Fleet.Army);
        byte[] before = m.At(record, bytes).ToArray(), aboard = passenger < 0 ? [] : m.At(Army.At(passenger), 4).ToArray();
        (int x0, int y0, int moves) = (m.I16(record), m.I16(record + 2), m.I16(record + movesAt));
        short sign = m.I16(Square(x0, y0));
        List<MoveOption> tiles = [];
        for (int x = Math.Max(1, x0 - moves); x <= Math.Min(Addresses.MapWidth - 1, x0 + moves); x++)
            for (int y = Math.Max(1, y0 - moves); y <= Math.Min(Addresses.MapHeight - 1, y0 + moves); y++)
            {
                short code = m.I16(Square(x, y));
                if ((x == x0 && y == y0) || (army ? !MapCode.IsLand(code) : code is < 0 or >= MapCode.FirstLand)) continue;
                for (int walk = 0; walk < 2 && (m.I16(record) != x || m.I16(record + 2) != y) && m.I16(record + movesAt) > 0; walk++)
                    if (army) scout.MoveArmy(number, x, y);
                    else scout.MoveFleet(number, x, y);
                if (m.I16(record) == x && m.I16(record + 2) == y) tiles.Add(new(x, y, moves - m.I16(record + movesAt)));
                m.SetI16(Square(m.I16(record), m.I16(record + 2)), m.I16(record + cellAt));
                before.CopyTo(m.At(record, bytes));
                if (passenger >= 0) aboard.CopyTo(m.At(Army.At(passenger), 4));
                m.SetI16(Square(x0, y0), sign);
            }
        return new(new MovesView([.. tiles.Where(t => t.Cost > 0).OrderBy(t => t.Cost).ThenBy(t => t.Y).ThenBy(t => t.X)]));
    }

    // ---- Orders

    /// <summary>Told of every order and of the end of every turn, for a record that can be played again.</summary>
    public Action<string, JsonObject?>? Ordered { get; set; }

    public OrderOutcome Order(string verb, JsonObject? arguments)
    {
        stage.BeforeOrder();
        Ordered?.Invoke(verb, arguments);
        if (Over) return new(false, "over", "The game is over.");
        refusal = null;
        byte[] before = m.Image.ToArray();
        bool done;
        try
        {
            done = Give(verb, arguments ?? []);
            stage.Fight();
        }
        catch (KeyNotFoundException e)
        {
            (done, refusal) = (false, e.Message);
        }
        catch (DivideByZeroException)
        {
            before.CopyTo(m.Image);
            stage.WentBack();
            (done, refusal) = (false, "the original would crash");
            Faults++;
        }
        Name(null);
        if (!done) Refused[verb + ": " + (refusal ?? "nothing happened")] = Refused.GetValueOrDefault(verb + ": " + (refusal ?? "nothing happened")) + 1;
        return new(done, done ? null : "refused", refusal);
    }

    private void Select(int army = -1, int fleet = -1, int city = -1)
    {
        (s.X, s.Y, s.City, s.Army, s.Fleet) = (-1, -1, -1, -1, -1);
        m.SetI16(Addresses.SelectedArmy, -1);
        m.SetI16(Addresses.SelectedFleet, -1);
        int at = army >= 0 ? Army.At(army) : fleet >= 0 ? Fleet.At(fleet) : City.At(city) + City.X;
        game.ClickOnMap(s, m.I16(at), m.I16(at + 2), false);
        stage.Chosen(m.I16(at), m.I16(at + 2));
    }

    private static void Spin(Action<bool, bool> button, int amount)
    {
        for (; amount >= 100; amount -= 100) button(true, false);
        for (; amount > 0; amount -= 10) button(false, false);
    }

    private bool Give(string verb, JsonObject o)
    {
        int Number(string name) => o[name]!.GetValue<int>();
        string Word(string name) => o[name]!.GetValue<string>();
        int nation = Nation.At(Me);
        switch (verb)
        {
            case "move":
            {
                int a = ArmyOf(Word("army_id")), moves = A(a, Army.Moves);
                Select(army: a);
                game.ClickOnMap(s, Number("x"), Number("y"), false);
                return A(a, Army.Moves) < moves;            // like the strategist's own game, which also takes an order to go too far
            }
            case "move-fleet":
            {
                int f = FleetOf(Word("fleet_id"));
                Select(fleet: f);
                game.ClickOnMap(s, Number("x"), Number("y"), false);
                return F(f, Fleet.X) == Number("x") && F(f, Fleet.Y) == Number("y");
            }
            case "attack-army":
            {
                (int a, int d) = (ArmyOf(Word("army_id")), ArmyOf(Word("target_army_id")));
                Select(army: a);
                int fought = Battles;
                game.ClickOnMap(s, A(d, Army.X), A(d, Army.Y), false);
                stage.Fight();
                return Battles > fought;
            }
            case "besiege-city":
            {
                (int a, int c) = (ArmyOf(Word("army_id")), City.At(cityNumbers[Word("city_id")]));
                Select(army: a);
                int moves = A(a, Army.Moves);
                game.ClickOnMap(s, m.I16(c + City.X), m.I16(c + City.Y), false);
                return moves > 0 && (A(a, Army.Owner) != Me || A(a, Army.Moves) == 0);
            }
            case "embark-army":
            {
                (int a, int f) = (ArmyOf(Word("army_id")), FleetOf(Word("fleet_id")));
                Select(army: a);
                game.ClickOnMap(s, F(f, Fleet.X), F(f, Fleet.Y), false);
                return F(f, Fleet.Army) == a;
            }
            case "disembark-army":
            {
                int a = ArmyOf(Word("army_id")), f = Enumerable.Range(0, m.I16(Addresses.FleetCount)).First(f => F(f, Fleet.Owner) == Me && F(f, Fleet.Army) == a);
                Select(fleet: f);
                game.ClickOnMap(s, Number("x"), Number("y"), false);
                return F(f, Fleet.Army) < 0;
            }
            case "join-armies":
            {
                (int a, int b) = (ArmyOf(Word("army_id")), ArmyOf(Word("absorbed_army_id")));
                foreach ((int stays, int goes) in ((int, int)[])[(a, b), (b, a)])
                {
                    // The original takes the last of the armies beside this one.
                    int taken = Enumerable.Range(0, m.I16(Addresses.ArmyCount)).LastOrDefault(i => i != stays && A(i, Army.Owner) == Me
                        && Math.Max(Math.Abs(A(i, Army.X) - A(stays, Army.X)), Math.Abs(A(i, Army.Y) - A(stays, Army.Y))) == 1, -1);
                    if (taken != goes) continue;
                    Select(army: stays);
                    game.JoinArmies(s);
                    if (A(goes, Army.Owner) >= 0) return false;
                    if (stays != a) (armyIds[a], armyIds[b]) = (armyIds[b], armyIds[a]);
                    return true;
                }
                refusal = "another army is in the way";
                return false;
            }
            case "army-transfer":
            {
                // "a3:b" is the fourth unit of the first army going to the second. The numbers are those before the first step.
                (int a, int b) = (ArmyOf(Word("army_id")), ArmyOf(Word("partner_army_id")));
                (bool FromA, int Unit)[] steps = o["unit_steps"] is JsonArray all
                    ? [.. all.Select(t => t!.GetValue<string>()).Select(t => (t[0] == 'a', int.Parse(t[1..t.IndexOf(':')], CultureInfo.InvariantCulture)))]
                    : [.. o["units"]!.AsArray().Select(u => (true, u!.GetValue<int>()))];
                foreach ((int chosen, int partner) in ((int, int)[])[(a, b), (b, a)])
                {
                    Select(army: chosen);
                    if (game.TransferBetweenArmies(s) is not { } d) return false;
                    if (d.Numbers[1] != partner)            // the original takes the last of the armies beside this one
                    {
                        d.Cancel();
                        continue;
                    }
                    List<(bool OfA, int Unit)> ofA = [.. Units(a).Select(u => (true, u))], ofB = [.. Units(b).Select(u => (false, u))];
                    foreach ((bool fromA, int unit) in steps)
                    {
                        (var from, var to) = fromA ? (ofA, ofB) : (ofB, ofA);
                        int line = from.IndexOf((fromA, unit));
                        bool first = fromA == (chosen == a);
                        if (line >= 0) d.Transfer(first, new HashSet<int> { line });
                        if (line < 0 || d.Lists[first ? 0 : 1].Count == from.Count)     // no such unit, or no room for it
                        {
                            refusal ??= "the unit does not go over";
                            d.Cancel();
                            return false;
                        }
                        to.Add(from[line]);
                        from.RemoveAt(line);
                    }
                    d.Accept();
                    return true;
                }
                refusal = "another army is in the way";
                return false;
            }
            case "split-army":
            {
                int a = ArmyOf(Word("army_id")), all = Troops(a);
                var leaving = o["unit_indexes"]!.AsArray().Select(u => u!.GetValue<int>()).ToHashSet();
                Select(army: a);
                if (game.SplitArmy(s) is not { } d) return false;
                int going = Units(a).Where(leaving.Contains).Sum(u => (int)m.I16(Army.UnitAt(a, u) + Unit.Troops));
                d.Transfer(true, leaving);
                for (int tons = (int)((long)A(a, Army.Supplies) * going / all) / 10 * 10; tons > 0; tons -= tons >= 100 ? 100 : 10) d.ChangeSupplies(tons >= 100, true);
                for (int money = (int)((long)A(a, Army.Money) * going / all) / 10 * 10; money > 0; money -= money >= 100 ? 100 : 10) d.ChangeMoney(money >= 100, true);
                d.Accept();
                Name(Word("new_army_id"));
                return true;
            }
            case "join-units" or "disband-unit":
            {
                int a = ArmyOf(Word("army_id")), count = Units(a).Count();
                Select(army: a);
                if (game.ChangeUnits(s) is not { } d) return false;
                if (verb == "join-units") d.Join(o["unit_indexes"]!.AsArray().Select(u => u!.GetValue<int>()).ToHashSet());
                else d.Disband(new HashSet<int> { Number("unit_index") });
                d.Accept();
                return Units(a).Count() < count;
            }
            case "buy" or "buy-fleet-supply":
            {
                bool army = verb == "buy";
                int unit = army ? ArmyOf(Word("army_id")) : FleetOf(Word("fleet_id")), c = cityNumbers[Word("city_id")];
                if (army) Select(army: unit);
                else Select(fleet: unit);
                if ((army ? game.SupplyArmy(s) : game.SupplyFleet(s)) is not { } d || !Provider(d, c)) return false;
                int before = army ? A(unit, Army.Supplies) : F(unit, Fleet.Supplies);
                if (m.I16(City.At(c) + City.Owner) == Me) Spin(d.ChangeSupplies, Number("tons"));
                else
                {
                    Spin(d.ChangeBuying, Number("tons"));
                    d.Buy();
                }
                d.Accept();
                return (army ? A(unit, Army.Supplies) : F(unit, Fleet.Supplies)) > before;
            }
            case "transfer-money":
            {
                int a = ArmyOf(Word("unit_id")), before = A(a, Army.Money);
                Select(army: a);
                if (game.SupplyArmy(s) is not { } d) return false;
                if (d.Numbers[7] < 0)
                {
                    refusal = "no city beside the army";
                    return false;
                }
                Spin(d.ChangeMoney, Number("amount"));
                d.Accept();
                return A(a, Army.Money) > before;
            }
            case "hire-mercenary":
            {
                int a = ArmyOf(Word("army_id")), units = Units(a).Count();
                Select(army: a);
                if (game.HireMercenaries(s) is not { } d) return false;
                int line = d.Numbers.Skip(4).ToList().IndexOf(201 + Number("pool_slot"));
                if (line < 0)
                {
                    refusal = "the dialog is about another city";
                    return false;
                }
                d.Choose(line);
                d.Recruit();
                if (!d.Closed) d.Accept();
                return Units(a).Count() > units;
            }
            case "recruit-standing":
            {
                int c = cityNumbers[Word("city_id")], type = Array.IndexOf(Types, Word("unit_type_id")), size = Number("troops"), before = m.I32(nation + Nation.Treasury);
                Game.RecruitsDialog d = game.Recruiting();
                int line = d.Numbers.Skip(4).ToList().IndexOf(c);
                if (line >= 0)
                {
                    d.ChooseCity(line);
                    d.ChooseType(type);
                    for (int i = 0; i < 40; i++) d.ChangeSize(true, false);
                    if (d.Numbers[2] == size) d.RecruitUnit();
                    else refusal = $"size {d.Numbers[2]}";
                }
                d.Accept();
                return m.I32(nation + Nation.Treasury) < before;
            }
            case "mobilize":
            {
                int slot = Number("slot"), c = m.I16(Nation.RecruitAt(Me, slot) + Recruit.City);
                Game.RecruitsDialog d = game.Recruiting();
                d.ChooseCity(d.Numbers.Skip(4).ToList().IndexOf(c));
                int line = Enumerable.Range(0, slot).Count(i => m.I16(Nation.RecruitAt(Me, i) + Recruit.Troops) > 0 && m.I16(Nation.RecruitAt(Me, i) + Recruit.City) == c);
                d.Mobilise(new HashSet<int> { line });
                d.Accept();
                Name(Word("new_army_id"));
                return refusal is null;
            }
            case "order-city":
            {
                int c = cityNumbers[Word("city_id")];
                Select(city: c);
                if (game.Fortify(s) is not { } d) return false;
                for (int i = Number("points"); i > 0; i--) d.Change(false, false);
                d.Accept();
                return true;
            }
            case "set-tax":
            {
                Game.TaxDialog d = game.ChangeTax();
                d.Set(Number("rate"));
                d.Accept();
                return true;
            }
            case "propose-alliance": return Propose(Array.IndexOf(nations, Word("nation_id")), Relation.Alliance);
            case "propose-trade": return Propose(Array.IndexOf(nations, Word("nation_id")), Relation.Trade);
            case "accept-offer":
                answered = true;
                return Propose(m.I16(Addresses.PendingOffer), m.I16(Addresses.PendingOffer + 2));
            case "decline-offer":
                answered = true;
                return true;
            case "order-fleet":
            {
                int fleets = m.I16(Addresses.FleetCount), ships = Number("ships");
                if (game.BuildNewFleet() is not { } d) return false;
                for (int i = ships / 10; i > 0; i--) d.Change(true, false);
                for (int i = ships % 10; i > 0; i--) d.Change(false, false);
                d.Accept();
                Name(Word("new_fleet_id"));
                return m.I16(Addresses.FleetCount) > fleets;
            }
            case "repair-fleet":
            {
                Select(fleet: FleetOf(Word("fleet_id")));
                if (game.RepairFleet(s) is not { } d) return false;
                for (int i = Number("points"); i > 0; i--) d.Change(false, false);
                d.Accept();
                return true;
            }
            default: throw new NotSupportedException(verb);
        }
    }

    private bool Provider(Game.SupplyDialog d, int city)
    {
        int line = d.Numbers[2] == city ? 0 : d.Numbers[3] == city ? 1 : -1;
        if (line < 0) refusal = "the city is not in the dialog";
        else d.ChooseProvider(line);
        return line >= 0;
    }

    private bool Propose(int nation, int relation)
    {
        Game.PoliticsDialog d = game.Politics();
        d.Propose(nation, relation);
        d.Accept();
        return m.I16(Nation.At(Me) + Nation.Relations + nation * 2) == relation;
    }

    public void EndTurn()
    {
        answered = false;
        Ordered?.Invoke("end", null);
        byte[] before = m.Image.ToArray();
        Renumber(() =>
        {
            for (uint attempt = 1; ; attempt++)
                try
                {
                    stage.EndTurn();
                    return;
                }
                catch (DivideByZeroException) when (attempt < 50)       // like the program: back to before the order, with other random numbers
                {
                    Faults++;
                    before.CopyTo(m.Image);
                    stage.WentBack();
                    m.SetU32(Addresses.RandomSeed, m.U32(Addresses.RandomSeed) + attempt * 104729);
                }
        });
    }

    // ---- What the stage tells

    public string NameOf(int n) => nations[n];

    /// <summary>The original refuses the last order, and says why.</summary>
    public void Refuse(string message) => refusal ??= message;

    /// <summary>A battle of the player is over.</summary>
    public void Fought(bool won)
    {
        Battles++;
        if (won) BattlesWon++;
    }
}
