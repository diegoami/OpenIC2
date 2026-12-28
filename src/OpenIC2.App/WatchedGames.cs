namespace OpenIC2.App;

public sealed partial record WatchedGame
{
    /// <summary>
    /// The two best games with each nation, out of 90, with all fixes: random numbers 101 to 130, each with every way of playing. A victory is better the earlier it comes.
    /// </summary>
    public static readonly WatchedGame[] All =
    [
        new(0, 116, Style.Paying, 416, 334, 334),
        new(0, 128, Style.Paying, 444, 334, 334),
        new(1, 115, Style.Careful, 310, 334, 334),
        new(1, 116, Style.Paying, 392, 334, 334),
        new(2, 127, Style.Standard, 351, 334, 334),
        new(2, 108, Style.Paying, 352, 334, 334),
        new(3, 116, Style.Paying, 301, 334, 334),
        new(3, 124, Style.Standard, 320, 334, 334),
        new(4, 117, Style.Careful, 480, 316, 316),
        new(4, 124, Style.Paying, 480, 315, 315),
        new(5, 104, Style.Standard, 480, 103, 112),
        new(5, 101, Style.Standard, 480, 76, 79),
        new(6, 105, Style.Paying, 480, 243, 243),
        new(6, 114, Style.Standard, 480, 156, 161),
        new(7, 127, Style.Paying, 445, 334, 334),
        new(7, 125, Style.Careful, 460, 334, 334),
        new(8, 126, Style.Standard, 480, 249, 249),
        new(8, 129, Style.Paying, 480, 249, 249),
        new(9, 124, Style.Careful, 50, 0, 16),
        new(9, 113, Style.Standard, 39, 9, 14),
        new(10, 130, Style.Standard, 86, 9, 14),
        new(10, 103, Style.Standard, 66, 13, 14),
        new(11, 122, Style.Paying, 480, 326, 326),
        new(11, 105, Style.Standard, 480, 279, 279),
        new(12, 118, Style.Standard, 33, 0, 11),
        new(12, 128, Style.Standard, 31, 0, 11),
        new(13, 109, Style.Standard, 480, 316, 316),
        new(13, 120, Style.Paying, 480, 245, 245),
        new(14, 108, Style.Standard, 480, 326, 326),
        new(14, 122, Style.Paying, 480, 324, 324),
        new(15, 106, Style.Paying, 480, 311, 312),
        new(15, 130, Style.Standard, 480, 300, 300),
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
        Style.Standard,    // Celtiberia
        Style.Standard,    // Illyria
        Style.Standard,    // Dacia
        Style.Standard,    // Bithynia
        Style.Standard,    // Galatia
        Style.Standard,    // Armenia
        Style.Standard,    // Media
        Style.Standard,    // Thracia
    ];
}
