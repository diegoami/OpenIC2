using System.Security.Cryptography;
using System.Text.Json;
using OpenIC2.Original;

namespace OpenIC2.App;

/// <summary>The player's own copy of the game. It is only read.</summary>
public sealed class OriginalFiles
{
    /// <summary>The program and data that the rules were compared with.</summary>
    private const string KnownProgram = "9d753d5de78801f2368d06125cc87f296b92f671b686c39fd6ac149838ebba31",
        KnownData = "94d0ccfc67148d727de4c4e60aefc3c53ba9e67775bd689f0fcb2e23c12e5fbd";
    private const string ProgramName = "Imperial Conquest 2.exe", DataName = "Imperial Conquest 2.dat";
    private static readonly string[] Windows = ["TPremierForm", "TAreaMap", "TUnitMap", "TInformation", "TPickLeaders"];

    private OriginalFiles(string folder, byte[] program, byte[] data)
    {
        (Folder, Data) = (folder, data);
        Resources = new ProgramResources(program);
        foreach (string window in Windows) Resources.Form(window);
        IsKnown = Is(program, KnownProgram) && Is(data, KnownData);
        static bool Is(byte[] file, string hash) => Convert.ToHexStringLower(SHA256.HashData(file)) == hash;
    }

    public string Folder { get; }
    public byte[] Data { get; }
    public ProgramResources Resources { get; }

    /// <summary>False for another version, which may still work.</summary>
    public bool IsKnown { get; }

    /// <summary>Opens the game in a folder. Upper and lower case do not matter, also on Linux.</summary>
    /// <exception cref="InvalidDataException">A file is missing or cannot be used. The message is for the player.</exception>
    public static OriginalFiles Open(string folder)
    {
        try
        {
            return new OriginalFiles(folder, File.ReadAllBytes(Need(ProgramName)), File.ReadAllBytes(Need(DataName)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new InvalidDataException($"The files in this folder cannot be read: {e.Message}", e);
        }
        string Need(string name) => Find(folder, name) ?? throw new InvalidDataException($"There is no \"{name}\" in this folder.");
    }

    public string? Help => Find(Folder, "Imperial Conquest 2.hlp");

    public string? Sound(int number) => Directory.EnumerateDirectories(Folder)
        .Where(d => Path.GetFileName(d).Equals("WAVS", StringComparison.OrdinalIgnoreCase)).Select(d => Find(d, $"Sound{number}.wav")).FirstOrDefault();

    private static string? Find(string folder, string name) => Directory.Exists(folder)
        ? Directory.EnumerateFiles(folder).FirstOrDefault(f => Path.GetFileName(f).Equals(name, StringComparison.OrdinalIgnoreCase)) : null;
}

/// <summary>What OpenIC2 remembers between games.</summary>
public sealed record Settings(string? Folder = null, int Scale = 1, OpenIC2.Engine.Fixes Fixes = OpenIC2.Engine.Fixes.All, int Speed = 1, bool FastBattles = false,
    bool ComputerBattlesOnMap = false, bool JointAlliance = false, bool ShowOpponentActivity = true)
{
    public static string DefaultFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create), "OpenIC2", "settings.json");

    public static Settings Load(string file)
    {
        try
        {
            return JsonSerializer.Deserialize<Settings>(File.ReadAllText(file)) ?? new Settings();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new Settings();
        }
    }

    /// <summary>Failing to remember is no reason to stop the game.</summary>
    public void Save(string file)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, JsonSerializer.Serialize(this));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
