namespace OpenIC2.Engine;

/// <summary>Original addresses, sizes and capacities of the game state.</summary>
public static class Addresses
{
    public const int RandomSeed = 0x45E030;

    /// <summary>Map cells: 320 columns of 140 words, column first.</summary>
    public const int Map = 0x45E870;
    public const int MapWidth = 320, MapHeight = 140, MapColumnBytes = 0x118, MapBytes = 0x15E00;

    public const int Nations = 0x474670;
    public const int NationCount = 16, NationBytes = 0x494;

    public const int UnitTypes = 0x478FB0;      // 5 records of 0x28 bytes
    public const int Grades = 0x47938C;         // names of qualities and of a recruit's readiness, 11 bytes each
    public const int MoveCosts = 0x4792F0;      // one word every 14 bytes, by terrain code
    public const int Seasons = 0x4794A0;        // 4 records of 10 bytes: name, then forage
    public const int StormCentres = 0x479540;   // 20 (x, y) word pairs
    public const int StormCentreCount = 20;

    public const int Cities = 0x479590;
    public const int CitiesBytes = 0x2C5C;

    public const int Armies = 0x47C1EC;
    public const int ArmyBytes = 0x290, ArmyCapacity = 200;

    public const int Fleets = 0x49C26C;
    public const int FleetBytes = 0x1A, FleetCapacity = 100;

    public const int MercenaryNames = 0x49CC94;      // 20 bytes each
    public const int MercenaryTemplates = 0x49D0A4;  // 200 records
    public const int MercenaryTemplateCount = 200;
    public const int Mercenaries = 0x49DA10;         // 50 records
    public const int MercenaryCount = 50, MercenaryBytes = 0xC;

    public const int LeaderNames = 0x49DC68;         // 16 nations x 12 names
    public const int LeaderNamesPerNation = 12, LeaderNameBytes = 0x1A;

    public const int SeatOrder = 0x49EFE8;           // 16 words
    public const int PendingOffer = 0x49F008;       // a nation, then the relation it offers

    public const int News = 0x49F994;
    public const int NewsBytes = 0x3D, NewsCapacity = 40;

    public const int InfoLines = 0x49F00C;           // the text of the information window, 0x3D bytes a line
    public const int LastInfoLine = 0x4A031C;        // -1 for none
    public const int LastNews = 0x4A031E;            // index of the last news line
    public const int CurrentNation = 0x4A0320;
    public const int CurrentSeat = 0x4A0322;
    public const int ArmyCount = 0x4A0324;
    public const int FleetCount = 0x4A0326;
    public const int SelectedArmy = 0x4A0328;
    public const int SelectedFleet = 0x4A032A;
    public const int FallenLeader = 0x4A032C;        // nation whose human player is being overthrown
    public const int Season = 0x4A032E;
    public const int Week = 0x4A0330;
    public const int Year = 0x4A0332;
    public const int GameSaved = 0x4A0334;           // name inferred from its uses
    public const int WindowLeft = 0x4A0338, WindowTop = 0x4A033A, WindowHeight = 0x4A033C, WindowWidth = 0x4A033E;

    public const int FleetsMove = 0x4A0340;          // the computer moves its fleets, not its armies
    public const int TerrainNames = 0x4792E4;        // 14 bytes each
    public const int RelationNames = 0x4794C8;       // 6 bytes each
    public const int Junctions = 0x4790A8;           // 59 places on the computer's roads and sea lanes
    public const int Roads = 0x479194;               // 4 regions of 7 roads of 8 junctions, -1 for none
    public const int Islands = 0x4794E8;             // 8 rectangles: left, right, top, bottom, all exclusive
    public const int NorthernShores = 0x479528;      // 6 corners: everything up and left of one is the north-west

    public const int BattleUnits = 0x4A0344, BattleUnitsBytes = 0x6E0;
    public const int BattleGrid = 0x4A0A24, BattleGridBytes = 0x150;
    public const int BattleWords = 0x4A0B74;         // four words, the first two the armies
    public const int BattleSide = 0x4A0B78;          // whose turn it is: 0 for the attacker, 1 for the defender
    public const int BattleTurn = 0x4A0B7A;
    public const int InBattle = 0x4A0B7C;
    public const int BattleFlag = 0x4A0B7D;          // the armies are placed, and fight

    // What the battle map remembers between clicks. None of it is saved.
    public const int DelayNation = 0x45E698, DelayAttack = 0x45E69A, DelayShot = 0x45E69C;
    public const int ComputerGeneral = 0x45E6A4;     // a flag for each side: the computer leads a human player's army
    public const int BattleOver = 0x45E6A6;
    public const int BattleInterrupted = 0x45E6A7;
    public const int BattleSelected = 0x45E6A8;      // a unit, or -1
    public const int BattleNation = 0x45E6AA;
    public const int BattleEnemies = 0x45E6AC, BattleOwn = 0x45E6AE;       // the first unit of each side
    public const int BattleTargets = 0x45E6B0;       // for each unit, the enemy the computer sends it to
    public const int BattleCursor = 0x45E700;        // a square, x -1 for none

    public const int Matchups = 0x47946C;            // strength of one unit type against another, 5 rows of 5 words
    public const int MoraleNames = 0x4793FC;         // 11 bytes each
    public const int Formations = 0x479078;          // 5 rows of 4 unit types
    public const int ComputerOrder = 0x4790A0;       // 5 unit types

    // The result of a battle and the terms after it, kept while their dialogs are open.
    public const int TermsWinner = 0x4A0BB0, TermsLoser = 0x4A0BB2, TermsSum = 0x4A0BB4;
    public const int TermsWinnerLimit = 0x4A0BB6, TermsLoserLimit = 0x4A0BB8;
    public const int ResultWinner = 0x4A0BC0, ResultLoser = 0x4A0BC2;       // armies
    public const int ResultFirstUnit = 0x4A0BC4;
    public const int ResultWinnerNation = 0x4A0BC6, ResultLoserNation = 0x4A0BC8;
}
