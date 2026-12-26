namespace OpenIC2.App;

public sealed partial record WatchedGame
{
    /// <summary>The two best games with each nation, out of 60: random numbers 101 to 130, standard and careful. A victory is better the earlier it comes.</summary>
    public static readonly WatchedGame[] All =
    [
        new(0, 110, 454, 334, 334),
        new(0, 101, 480, 292, 292),
        new(1, 108, 425, 334, 334),
        new(1, 111, 442, 334, 334),
        new(2, 102, 427, 334, 334),
        new(2, 104, 429, 334, 334),
        new(3, 101, 349, 334, 334),
        new(3, 101, 363, 334, 334),
        new(4, 109, 480, 280, 287),
        new(4, 103, 480, 277, 277),
        new(5, 106, 480, 66, 70),
        new(5, 103, 126, 8, 19),
        new(6, 108, 118, 26, 41),
        new(6, 102, 69, 22, 36),
        new(7, 103, 480, 322, 322),
        new(7, 102, 480, 320, 320),
        new(8, 105, 480, 162, 164),
        new(8, 110, 480, 157, 167),
        new(9, 109, 41, 6, 12),
        new(9, 105, 96, 8, 10),
        new(10, 110, 122, 0, 11),
        new(10, 109, 102, 9, 10),
        new(11, 110, 441, 334, 334),
        new(11, 102, 480, 197, 204),
        new(12, 101, 36, 0, 10),
        new(12, 109, 186, 7, 9),
        new(13, 105, 480, 205, 215),
        new(13, 106, 480, 204, 206),
        new(14, 103, 480, 292, 292),
        new(14, 108, 480, 275, 275),
        new(15, 110, 480, 280, 280),
        new(15, 101, 480, 268, 270),
    ];
}
