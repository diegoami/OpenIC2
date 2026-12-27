namespace OpenIC2.App;

public sealed partial record WatchedGame
{
    /// <summary>
    /// The two best games with each nation, out of 90, with all fixes: random numbers 101 to 130, each with every way of playing. A victory is better the earlier it comes.
    /// </summary>
    public static readonly WatchedGame[] All =
    [
        new(0, 102, Style.Careful, 480, 311, 311),
        new(0, 117, Style.Paying, 480, 311, 311),
        new(1, 117, Style.Paying, 361, 334, 334),
        new(1, 112, Style.Paying, 372, 334, 334),
        new(2, 105, Style.Paying, 328, 334, 334),
        new(2, 129, Style.Paying, 351, 334, 334),
        new(3, 112, Style.Careful, 288, 334, 334),
        new(3, 120, Style.Paying, 299, 334, 334),
        new(4, 130, Style.Paying, 420, 334, 334),
        new(4, 116, Style.Paying, 480, 321, 321),
        new(5, 101, Style.Standard, 480, 127, 158),
        new(5, 110, Style.Careful, 480, 75, 76),
        new(6, 127, Style.Standard, 480, 275, 275),
        new(6, 128, Style.Paying, 480, 229, 232),
        new(7, 106, Style.Standard, 473, 334, 334),
        new(7, 121, Style.Paying, 480, 327, 327),
        new(8, 103, Style.Standard, 480, 245, 245),
        new(8, 128, Style.Careful, 480, 237, 237),
        new(9, 111, Style.Standard, 104, 0, 19),
        new(9, 113, Style.Standard, 44, 7, 16),
        new(10, 130, Style.Standard, 82, 8, 14),
        new(10, 103, Style.Standard, 66, 13, 14),
        new(11, 113, Style.Paying, 480, 203, 203),
        new(11, 129, Style.Paying, 480, 188, 190),
        new(12, 117, Style.Careful, 102, 7, 11),
        new(12, 124, Style.Standard, 32, 0, 11),
        new(13, 106, Style.Standard, 480, 262, 262),
        new(13, 107, Style.Standard, 480, 232, 232),
        new(14, 118, Style.Standard, 480, 322, 322),
        new(14, 115, Style.Standard, 480, 318, 318),
        new(15, 122, Style.Standard, 480, 296, 296),
        new(15, 129, Style.Paying, 480, 283, 283),
    ];

    /// <summary>
    /// How the strategist plays each nation when the game is not a listed one. Paying is for the nations that it clearly helps, see docs/strategist-v5.md. For the others the better of
    /// the first two ways in the same games: more victories, else more cities at the end.
    /// </summary>
    public static readonly Style[] Usual =
    [
        Style.Standard,    // Rome
        Style.Paying,    // Carthage
        Style.Paying,    // Seleucid
        Style.Paying,    // Ptolemaic
        Style.Standard,    // Macedonia
        Style.Standard,    // Numidia
        Style.Standard,    // Gaul
        Style.Standard,    // Greece
        Style.Standard,    // Celtiberia
        Style.Standard,    // Illyria
        Style.Standard,    // Dacia
        Style.Standard,    // Bithynia
        Style.Standard,    // Galatia
        Style.Careful,    // Armenia
        Style.Standard,    // Media
        Style.Standard,    // Thracia
    ];
}
