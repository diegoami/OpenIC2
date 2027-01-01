using OpenIC2.Engine;
using OpenIC2.Strategy;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace OpenIC2.Trial;

// A YAML file can omit any option or strategist setting.
internal sealed record TrialOptions
{
    public string Planning { get; set; } = "standard";
    public string General { get; set; } = "focus3";
    public string Sight { get; set; } = "player";
    public string Arm { get; set; } = "baseline";
    public bool Council { get; set; } = true;
    public string Battles { get; set; } = "map";
    public string Others { get; set; } = "formula";
    public string Fixes { get; set; } = "none";
    public int Turns { get; set; } = 480;
    public Dictionary<string, string>? Settings { get; set; }

    public static TrialOptions Load(string path)
    {
        using var file = File.OpenText(path);
        return new DeserializerBuilder()
            .WithNamingConvention(CamelCaseNamingConvention.Instance)
            .WithDuplicateKeyChecking()
            .Build().Deserialize<TrialOptions>(file)
            ?? throw new ArgumentException("The strategist configuration is empty.");
    }

    public TrialProfile Resolve()
    {
        bool careful = Choice(Planning, "planning", "conservative", "standard");
        int general = General switch
        {
            "focus3" => 3,
            "focus2" => 2,
            "computer" => 0,
            _ => throw new ArgumentException("general must be focus3, focus2, or computer."),
        };
        bool exact = Choice(Sight, "sight", "exact", "player");
        if (Arm is not ("baseline" or "caution" or "roles" or "both" or "specialists" or "combined" or "zero" or "one"))
            throw new ArgumentException("arm must be baseline, caution, roles, both, specialists, combined, zero, or one.");
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(Turns, "turns");
        var settings = StrategistSettings.ForPlanning(careful).With(Settings ?? []);
        var manner = new Manner(careful, general, exact, Arm, Council) { Settings = settings };
        return new TrialProfile(manner, Choice(Battles, "battles", "map", "formula"),
            Choice(Others, "others", "map", "formula"),
            Choice(Fixes, "fixes", "all", "none") ? Engine.Fixes.All : Engine.Fixes.None, Turns);
    }

    private static bool Choice(string value, string name, string first, string second) =>
        value == first ? true : value == second ? false : throw new ArgumentException($"{name} must be {first} or {second}.");
}

// Store the resolved profile with each victory, including settings inherited from a planning style.
internal sealed record TrialProfile(Manner Manner, bool BattlesOnMap, bool OthersOnMap, Fixes Fixes, int Turns)
{
    public string General => Manner.General switch { 3 => "focus3", 2 => "focus2", _ => "computer" };
}
