using OpenIC2.Engine;
using OpenIC2.Strategy;

namespace OpenIC2.App;

public sealed partial record WatchedGame
{
    /// <summary>
    /// The two best games with each nation out of 60, with all fixes and random numbers 101 to 130 in Standard and Careful. Earlier victories rank first.
    /// </summary>
    private static readonly WatchedGame[] Search =
    [
        new(0, 128, Style.Standard, 444, 334, 334),
        new(0, 111, Style.Standard, 478, 334, 334),
        new(1, 123, Style.Careful, 380, 334, 334),
        new(1, 116, Style.Careful, 387, 334, 334),
        new(2, 106, Style.Careful, 325, 334, 334),
        new(2, 115, Style.Standard, 343, 334, 334),
        new(3, 116, Style.Standard, 300, 334, 334),
        new(3, 128, Style.Standard, 302, 334, 334),
        new(4, 116, Style.Standard, 480, 325, 325),
        new(4, 118, Style.Careful, 480, 299, 301),
        new(5, 104, Style.Standard, 480, 158, 167),
        new(5, 123, Style.Careful, 480, 68, 68),
        new(6, 114, Style.Standard, 480, 267, 267),
        new(6, 113, Style.Standard, 480, 222, 222),
        new(7, 114, Style.Careful, 391, 334, 334),
        new(7, 117, Style.Careful, 420, 334, 334),
        new(8, 118, Style.Standard, 480, 264, 264),
        new(8, 105, Style.Careful, 480, 246, 248),
        new(9, 124, Style.Careful, 50, 0, 16),
        new(9, 113, Style.Standard, 39, 9, 14),
        new(10, 130, Style.Standard, 86, 9, 14),
        new(10, 103, Style.Standard, 66, 13, 14),
        new(11, 108, Style.Standard, 480, 310, 310),
        new(11, 110, Style.Careful, 480, 287, 287),
        new(12, 110, Style.Careful, 51, 0, 11),
        new(12, 118, Style.Standard, 33, 0, 11),
        new(13, 109, Style.Standard, 480, 320, 320),
        new(13, 110, Style.Standard, 480, 249, 249),
        new(14, 124, Style.Careful, 421, 334, 334),
        new(14, 106, Style.Standard, 452, 334, 334),
        new(15, 103, Style.Standard, 480, 324, 324),
        new(15, 130, Style.Standard, 480, 296, 297),
    ];

    /// <summary>
    /// How the strategist plays each nation when the game is not a listed one. Standard or Careful, whichever won more games, then whichever held more cities at the end.
    /// </summary>
    public static readonly Style[] Usual =
    [
        Style.Standard,    // Rome
        Style.Standard,    // Carthage
        Style.Careful,    // Seleucid
        Style.Standard,    // Ptolemaic
        Style.Careful,    // Macedonia
        Style.Standard,    // Numidia
        Style.Standard,    // Gaul
        Style.Careful,    // Greece
        Style.Careful,    // Celtiberia
        Style.Standard,    // Illyria
        Style.Standard,    // Dacia
        Style.Standard,    // Bithynia
        Style.Standard,    // Galatia
        Style.Standard,    // Armenia
        Style.Careful,    // Media
        Style.Standard,    // Thracia
    ];

    public static readonly WatchedGame[] All =
    [
        .. Search,
        new(4, 116, Style.Standard, 475, 334, 334) { Fixes = Fixes.None },
        new(3, 116, Style.Careful, 459, 334, 334)
        {
            Profile = new(Careful: true) { Settings = new StrategistSettings { Credit = 0.55, HoldUnity = 790 } },
        },
        new(3, 116, Style.Standard, 370, 334, 334)
        {
            ProfileName = "Expansion",
            Profile = new() { Settings = new StrategistSettings { Credit = 0.92, HoldUnity = 700, MarchUnits = 14 } },
        },
        new(3, 116, Style.Standard, 352, 334, 334)
        {
            ProfileName = "Mercenary recruiters",
            Profile = new() { Settings = new StrategistSettings { Recruiters = 2, PayQuarters = 12 } },
        },
        new(11, 108, Style.Standard, 474, 334, 334)
        {
            ProfileName = "Capital strikes",
            Profile = new() { Settings = new StrategistSettings { PrizeTowns = 4, Strikes = 3 } },
        },
        new(13, 109, Style.Standard, 480, 321, 321)
        {
            ProfileName = "Small shores",
            Profile = new() { Settings = new StrategistSettings { SmallShore = 1 } },
        },
        new(15, 135, Style.Standard, 480, 325, 325)
        {
            ProfileName = "Capital strikes",
            Profile = new() { Settings = new StrategistSettings { PrizeTowns = 4, Strikes = 3 } },
        },
        new(5, 128, Style.Careful, 480, 248, 248)
        {
            ProfileName = "Careful, combined",
            Profile = new(Careful: true, Arm: "combined"),
            Fixes = Fixes.None,
        },
        new(9, 157, Style.Standard, 480, 143, 151)
        {
            ProfileName = "Survival",
            Profile = new(Arm: "survival"),
        },
    ];
}
