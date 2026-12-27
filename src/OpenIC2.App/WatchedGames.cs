namespace OpenIC2.App;

public sealed partial record WatchedGame
{
    /// <summary>
    /// The two best games with each nation, out of 90, with all fixes: random numbers 101 to 130, each with every way of playing. A victory is better the earlier it comes.
    /// </summary>
    public static readonly WatchedGame[] All =
    [
        new(0, 111, Style.Paying, 432, 334, 334),
        new(0, 101, Style.Careful, 439, 334, 334),
        new(1, 101, Style.Paying, 364, 334, 334),
        new(1, 105, Style.Careful, 365, 334, 334),
        new(2, 107, Style.Paying, 370, 334, 334),
        new(2, 106, Style.Standard, 372, 334, 334),
        new(3, 117, Style.Paying, 333, 334, 334),
        new(3, 126, Style.Careful, 333, 334, 334),
        new(4, 122, Style.Paying, 480, 319, 319),
        new(4, 123, Style.Paying, 480, 305, 306),
        new(5, 128, Style.Careful, 480, 176, 176),
        new(5, 103, Style.Standard, 480, 84, 84),
        new(6, 113, Style.Standard, 480, 139, 139),
        new(6, 104, Style.Standard, 480, 71, 71),
        new(7, 113, Style.Paying, 424, 334, 334),
        new(7, 107, Style.Careful, 480, 325, 326),
        new(8, 128, Style.Careful, 480, 237, 249),
        new(8, 114, Style.Careful, 480, 224, 224),
        new(9, 111, Style.Standard, 120, 0, 18),
        new(9, 113, Style.Standard, 60, 9, 16),
        new(10, 130, Style.Standard, 82, 8, 14),
        new(10, 103, Style.Standard, 66, 13, 14),
        new(11, 126, Style.Paying, 480, 279, 279),
        new(11, 102, Style.Paying, 480, 272, 272),
        new(12, 118, Style.Standard, 30, 7, 12),
        new(12, 117, Style.Careful, 102, 7, 11),
        new(13, 111, Style.Paying, 425, 334, 334),
        new(13, 106, Style.Standard, 480, 283, 288),
        new(14, 114, Style.Paying, 451, 334, 334),
        new(14, 113, Style.Paying, 474, 334, 334),
        new(15, 130, Style.Paying, 480, 306, 306),
        new(15, 129, Style.Paying, 480, 294, 300),
    ];

    /// <summary>
    /// How the strategist plays each nation when the game is not a listed one. Paying is for the nations that it clearly helps, see docs/strategist-v5.md. For the others the better of
    /// the first two ways in the same games: more victories, else more cities at the end.
    /// </summary>
    public static readonly Style[] Usual =
    [
        Style.Careful,    // Rome
        Style.Paying,    // Carthage
        Style.Paying,    // Seleucid
        Style.Paying,    // Ptolemaic
        Style.Standard,    // Macedonia
        Style.Standard,    // Numidia
        Style.Standard,    // Gaul
        Style.Careful,    // Greece
        Style.Careful,    // Celtiberia
        Style.Standard,    // Illyria
        Style.Standard,    // Dacia
        Style.Standard,    // Bithynia
        Style.Standard,    // Galatia
        Style.Standard,    // Armenia
        Style.Standard,    // Media
        Style.Careful,    // Thracia
    ];
}
