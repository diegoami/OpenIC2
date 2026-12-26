namespace OpenIC2.App;

public sealed partial record WatchedGame
{
    /// <summary>The two best games with each nation, out of 60: random numbers 101 to 130, each with the strategist's standard and its careful manner. A victory is better the earlier it comes.</summary>
    public static readonly WatchedGame[] All =
    [
        new(0, 110, false, 454, 334, 334),
        new(0, 101, true, 480, 292, 292),
        new(1, 108, false, 425, 334, 334),
        new(1, 112, true, 433, 334, 334),
        new(2, 102, false, 427, 334, 334),
        new(2, 104, false, 429, 334, 334),
        new(3, 101, true, 349, 334, 334),
        new(3, 114, true, 379, 334, 334),
        new(4, 109, false, 480, 280, 287),
        new(4, 103, true, 480, 277, 277),
        new(5, 106, true, 480, 66, 70),
        new(5, 112, true, 480, 45, 49),
        new(6, 108, false, 118, 26, 41),
        new(6, 102, false, 69, 22, 36),
        new(7, 103, true, 480, 322, 322),
        new(7, 112, true, 480, 322, 322),
        new(8, 105, false, 480, 162, 164),
        new(8, 110, true, 480, 157, 167),
        new(9, 109, false, 41, 6, 12),
        new(9, 112, true, 37, 0, 11),
        new(10, 110, true, 122, 0, 11),
        new(10, 109, true, 102, 9, 10),
        new(11, 110, true, 441, 334, 334),
        new(11, 102, true, 480, 197, 204),
        new(12, 111, true, 96, 0, 10),
        new(12, 101, false, 36, 0, 10),
        new(13, 105, true, 480, 205, 215),
        new(13, 106, false, 480, 204, 206),
        new(14, 103, true, 480, 292, 292),
        new(14, 108, true, 480, 275, 275),
        new(15, 110, false, 480, 280, 280),
        new(15, 101, true, 480, 268, 270),
    ];

    /// <summary>For each nation, whether the careful manner did better in its 30 games than the standard one: more victories, else more cities at the end.</summary>
    public static readonly bool[] CarefulIsBetter =
    [
        false,    // Rome
        true,    // Carthage
        false,    // Seleucid
        false,    // Ptolemaic
        false,    // Macedonia
        true,    // Numidia
        false,    // Gaul
        true,    // Greece
        false,    // Celtiberia
        false,    // Illyria
        false,    // Dacia
        true,    // Bithynia
        false,    // Galatia
        false,    // Armenia
        true,    // Media
        true,    // Thracia
    ];
}
