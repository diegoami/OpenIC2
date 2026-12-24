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

    public const int SelectedNews = 0x4A031C;        // purpose not confirmed; reset by a new game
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

    public const int BattleUnits = 0x4A0344, BattleUnitsBytes = 0x6E0;
    public const int BattleGrid = 0x4A0A24, BattleGridBytes = 0x150;
    public const int BattleWords = 0x4A0B74;         // four words, the first two the armies
    public const int InBattle = 0x4A0B7C;
    public const int BattleFlag = 0x4A0B7D;
}
