namespace OpenIC2.App;

public sealed partial record WatchedGame
{
    /// <summary>The two best games with each nation, out of 60: random numbers 101 to 130, each with the strategist's standard and its careful manner. A victory is better the earlier it comes.</summary>
    public static readonly WatchedGame[] All =
    [
        new(0, 110, false, 454, 334, 334),
        new(0, 124, false, 480, 319, 319),
        new(1, 119, true, 402, 334, 334),
        new(1, 108, false, 425, 334, 334),
        new(2, 120, false, 409, 334, 334),
        new(2, 116, false, 425, 334, 334),
        new(3, 101, true, 349, 334, 334),
        new(3, 114, true, 379, 334, 334),
        new(4, 129, false, 480, 299, 304),
        new(4, 121, true, 480, 296, 296),
        new(5, 116, false, 480, 67, 68),
        new(5, 106, true, 480, 66, 70),
        new(6, 116, false, 480, 235, 236),
        new(6, 127, false, 121, 33, 47),
        new(7, 122, true, 480, 323, 323),
        new(7, 103, true, 480, 322, 322),
        new(8, 129, false, 480, 233, 241),
        new(8, 105, false, 480, 162, 164),
        new(9, 127, false, 74, 7, 18),
        new(9, 122, true, 98, 6, 17),
        new(10, 127, false, 70, 7, 12),
        new(10, 124, false, 138, 10, 11),
        new(11, 110, true, 441, 334, 334),
        new(11, 118, false, 480, 201, 201),
        new(12, 117, false, 76, 9, 20),
        new(12, 120, false, 132, 9, 14),
        new(13, 128, false, 480, 302, 302),
        new(13, 120, false, 480, 260, 260),
        new(14, 125, true, 457, 334, 334),
        new(14, 115, true, 480, 314, 314),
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
        false,    // Numidia
        false,    // Gaul
        true,    // Greece
        false,    // Celtiberia
        false,    // Illyria
        false,    // Dacia
        true,    // Bithynia
        false,    // Galatia
        false,    // Armenia
        true,    // Media
        false,    // Thracia
    ];
}
