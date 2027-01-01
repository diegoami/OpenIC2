using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using OpenIC2.Engine;
using OpenIC2.Strategy;

namespace OpenIC2.Trial;

/// <summary>All that was given to a game: orders, clicks in battles and answers to offers of peace, with a sum of the game's memory after every turn.</summary>
public sealed class Replay
{
    private readonly List<string> lines = [];
    private int next;

    public int Turns { get; private set; }

    /// <summary>Writes down what the strategist does from now on.</summary>
    public void Record(Table table)
    {
        RecordPilot(table.Pilot);
        table.Answered = Answer;
    }

    internal void RecordPilot(Autopilot pilot)
    {
        pilot.Seat.Ordered = (verb, arguments) => lines.Add($"o {verb} {arguments?.ToJsonString() ?? "{}"}");
        if (pilot.General is not { } general) throw new NotSupportedException("Only games with Focus can be recorded.");
        general.Clicked = (x, y, right) => lines.Add($"c {x} {y} {(right ? 1 : 0)}");
        general.TurnEnds = () => lines.Add("t");
        pilot.Relieved = () => lines.Add("g");
    }

    public void TurnOver(GameMemory m) => lines.Add("h " + Sum(m));

    /// <summary>Everything that was given, without the sums: the same for two games in which the same was done.</summary>
    public string Orders => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(string.Join('\n', lines))))[..16];

    private static string Sum(GameMemory m) => Convert.ToHexString(SHA256.HashData(m.Image))[..16];

    /// <summary>Gives the same to a new game, without a strategist. Says what differed first, or null.</summary>
    public string? Play(Table table)
    {
        (next, Turns) = (0, 0);
        table.Script = this;
        PlayerSeat seat = table.Pilot.Seat;
        table.Pilot.Seat.Ordered = null;
        table.Fight();
        while (next < lines.Count)
        {
            string[] line = lines[next++].Split(' ', 3);
            switch (line[0])
            {
                case "o" when line[1] == "end": seat.EndTurn(); break;
                case "o": seat.Order(line[1], (JsonObject)JsonNode.Parse(line[2])!); break;
                case "h":
                    if (Sum(seat.Memory) != line[1]) return $"another memory after turn {Turns}";
                    Turns++;
                    break;
                default: return $"line {next}: {lines[next - 1]} where an order was due";
            }
        }
        return null;
    }

    internal void Answer(bool yes) => lines.Add(yes ? "p 1" : "p 0");

    internal bool HasMore => next < lines.Count;

    internal void PlaySeatTurn(PlayerSeat seat)
    {
        while (HasMore && lines[next].StartsWith("o ", StringComparison.Ordinal))
        {
            string[] line = lines[next++].Split(' ', 3);
            if (line[1] == "end")
            {
                seat.EndTurn();
                break;
            }
            seat.Order(line[1], (JsonObject)JsonNode.Parse(line[2])!);
        }
    }

    internal void Checkpoint(GameMemory memory)
    {
        if (!HasMore || lines[next++] != "h " + Sum(memory))
            throw new InvalidDataException($"Campaign replay differed at checkpoint {Turns}.");
        Turns++;
    }

    internal void Lead(Game.Battle battle, Func<bool> over)
    {
        while (!over() && next < lines.Count)
        {
            string[] line = lines[next].Split(' ');
            if (line[0] is not ("c" or "t" or "g")) throw new InvalidDataException($"A battle without clicks at line {next + 1}.");
            next++;
            if (line[0] == "t") battle.EndTurn();
            else if (line[0] == "g") battle.LetComputerLead();
            else battle.Click(int.Parse(line[1], CultureInfo.InvariantCulture), int.Parse(line[2], CultureInfo.InvariantCulture), line[3] == "1");
        }
        if (!over()) throw new InvalidDataException("The record ended during a battle.");
    }

    internal bool Accepts()
    {
        if (!HasMore || lines[next] is not ("p 0" or "p 1"))
            throw new InvalidDataException($"No answer to a peace offer at line {next + 1}.");
        return lines[next++] == "p 1";
    }
}
