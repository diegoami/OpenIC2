namespace OpenIC2.App;

public sealed partial record WatchedGame
{
    /// <summary>The two best games with each nation, out of 60: random numbers 101 to 130, standard and careful. A victory is better the earlier it comes.</summary>
    public static readonly WatchedGame[] All =
    [
        new(0, 101, true, 480, 292, 292),
        new(0, 101, false, 480, 259, 259),
        new(1, 101, true, 480, 301, 301),
        new(1, 101, false, 480, 227, 241),
        new(2, 101, false, 480, 328, 328),
        new(2, 101, true, 480, 285, 285),
        new(3, 101, true, 349, 334, 334),
        new(3, 101, false, 363, 334, 334),
        new(4, 101, false, 480, 185, 185),
        new(4, 101, true, 167, 26, 54),
        new(5, 101, true, 270, 8, 17),
        new(5, 101, false, 77, 0, 11),
        new(6, 101, true, 30, 17, 28),
        new(6, 101, false, 26, 23, 28),
        new(7, 101, true, 480, 304, 304),
        new(7, 101, false, 480, 276, 276),
        new(8, 101, false, 116, 11, 21),
        new(8, 101, true, 94, 8, 20),
        new(9, 101, false, 76, 0, 9),
        new(9, 101, true, 36, 0, 9),
        new(10, 101, true, 48, 6, 10),
        new(10, 101, false, 138, 8, 9),
        new(11, 101, false, 45, 9, 15),
        new(11, 101, true, 49, 0, 13),
        new(12, 101, false, 36, 0, 10),
        new(12, 101, true, 35, 0, 9),
        new(13, 101, false, 480, 174, 178),
        new(13, 101, true, 480, 170, 174),
        new(14, 101, false, 480, 173, 173),
    ];
}
