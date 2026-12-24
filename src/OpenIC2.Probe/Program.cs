// Runs engine functions on request, so the harness can compare them with the original program.
// One JSON request per input line, one JSON reply per output line.
using System.Security.Cryptography;
using System.Text.Json;
using OpenIC2.Engine;

string? line;
while ((line = Console.ReadLine()) != null)
{
    using JsonDocument doc = JsonDocument.Parse(line);
    JsonElement q = doc.RootElement;
    Dictionary<string, object> reply = [];
    var m = new GameMemory();
    try
    {
        // A pattern in untouched memory shows any byte that one side writes and the other does not.
        int fill = Int("fill");
        for (int i = 0; fill >= 0 && i < m.Image.Length; i++) m.Image[i] = (byte)(fill + i * 7);
        m.SetU32(Addresses.RandomSeed, q.TryGetProperty("seed", out JsonElement s) ? s.GetUInt32() : 0);
        switch (q.GetProperty("op").GetString())
        {
            case "random":
                reply["values"] = q.GetProperty("limits").EnumerateArray().Select(x => DelphiRandom.Next(m, x.GetInt32())).ToArray();
                break;
            case "data":
                GameFiles.LoadData(m, Input("file"));
                break;
            case "game":
                WindowPlacement w = GameFiles.LoadGame(m, Input("file"));
                reply["window"] = new int[] { w.Left, w.Top, w.Height, w.Width };
                reply["loaded"] = Hash(m.Image);
                if (q.TryGetProperty("window", out JsonElement p))
                {
                    short[] v = p.EnumerateArray().Select(x => x.GetInt16()).ToArray();
                    w = new(v[0], v[1], v[2], v[3]);
                }
                Poke();
                var output = new MemoryStream();
                GameFiles.SaveGame(m, output, w);
                reply["saved"] = Hash(output.ToArray());
                break;
            case "new":
                GameFiles.LoadData(m, Input("file"));
                Poke();
                if (q.TryGetProperty("season", out JsonElement season))
                {
                    m.SetI16(Addresses.Season, season.GetInt32());
                    m.SetI16(Addresses.Week, Int("week"));
                    NewGame.RefreshMercenaries(m);
                    NewGame.MoveStorms(m);
                    NewGame.RefreshMercenaries(m);
                    NewGame.MoveStorms(m);
                }
                else NewGame.Initialise(m, (short)Int("screen"), (short)Int("top"));
                break;
            default:
                throw new ArgumentException("unknown op");
        }
        reply["state"] = Hash(m.Image);
        if (q.TryGetProperty("dump", out JsonElement dump)) File.WriteAllBytes(dump.GetString()!, m.Image.ToArray());
    }
    catch (InvalidDataException e)
    {
        reply = new() { ["error"] = e.Message };
    }
    Console.WriteLine(JsonSerializer.Serialize(reply));
    Console.Out.Flush();

    // Words to change first, as [address, value] pairs.
    void Poke()
    {
        if (!q.TryGetProperty("words", out JsonElement words)) return;
        foreach (JsonElement w in words.EnumerateArray()) m.SetI16(w[0].GetInt32(), w[1].GetInt32());
    }
    int Int(string name) => q.GetProperty(name).GetInt32();
    MemoryStream Input(string name) => new(File.ReadAllBytes(q.GetProperty(name).GetString()!));
}

static string Hash(ReadOnlySpan<byte> data) => Convert.ToHexStringLower(SHA256.HashData(data));
