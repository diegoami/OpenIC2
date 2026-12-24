namespace OpenIC2.Engine;

// Offsets inside the original's records. Names follow the save-format research in diegoami/ic2-conquest.

public static class City
{
    public const int Count = 334, Bytes = 0x22;
    public const int X = 0x0E, Y = 0x10, Owner = 0x12, Allegiance = 0x14, Loyalty = 0x16, Supplies = 0x18;
    public const int Fort = 0x1A;       // above 100: work in progress, 100 per point still to build plus the present level
    public const int Population = 0x1C, MaxPopulation = 0x1E, Tribute = 0x20;

    public static int At(int city) => Addresses.Cities + city * Bytes;
}

public static class Army
{
    public const int X = 0, Y = 2, Owner = 4, Moves = 6;
    public const int Cell = 8;          // the map cell it stands on; negative while aboard a fleet
    public const int Supplies = 0xA, Money = 0xC, Morale = 0xE;
    public const int Units = 0x10, UnitCount = 20, UnitBytes = 0x20;

    public static int At(int army) => Addresses.Armies + army * Addresses.ArmyBytes;
    public static int UnitAt(int army, int unit) => At(army) + Units + unit * UnitBytes;
}

public static class Unit
{
    public const int Label = 0;         // 0 for regulars, otherwise the mercenaries' origin
    public const int Type = 2, Troops = 4, Quality = 6, Name = 8;
}

public static class Fleet
{
    public const int X = 0, Y = 2, RouteX = 4, Owner = 8;
    public const int Countdown = 0xA;   // weeks to completion; -1 once launched
    public const int Moves = 0xC, Supplies = 0xE, Money = 0x10, Ships = 0x12;
    public const int Condition = 0x14;  // the building city while under construction
    public const int Army = 0x16;       // the army aboard, or -1
    public const int Cell = 0x18;       // the map cell it stands on: 0 sea, 1 storm

    public static int At(int fleet) => Addresses.Fleets + fleet * Addresses.FleetBytes;
}

public static class Nation
{
    public const int Name = 0, Leader = 0xB, Relations = 0x26;
    public const int Neighbours = 0x46; // one bit per nation
    public const int CityList = 0x48;
    public const int Recruits = 0x2E4, RecruitCount = 40, RecruitBytes = 8;
    public const int Wealth = 0x430, Treasury = 0x438, Unity = 0x440, Mobilization = 0x442, Capital = 0x444;
    public const int Cities = 0x446, Tax = 0x44A, TaxBase = 0x44C, Conqueror = 0x44E, Human = 0x490;
    public const int Hints = 0x46B;     // hints are on
    public const int Colours = 0x424;   // three, as 0x00BBGGRR: for the ground, the figure and its shade
    public const int ColouredAreaMap = 0x46C;
    /// <summary>Four words each: left, top, height, width of the area map, the unit map and the information window.</summary>
    public const int AreaMapPlace = 0x46E, UnitMapPlace = 0x476, InformationPlace = 0x47E;
    public const int MapY = 0x486, MapX = 0x488;       // the unit map's first square
    public const int ShownNation = 0x48A;
    public const int AttackPause = 0x48C, ShotPause = 0x48E;   // tenths of a second in battles

    public static int At(int nation) => Addresses.Nations + nation * Addresses.NationBytes;
    public static int RecruitAt(int nation, int slot) => At(nation) + Recruits + slot * RecruitBytes;
}

/// <summary>An entry in a nation's recruitment queue.</summary>
public static class Recruit
{
    public const int State = 0, Type = 2, Troops = 4, City = 6;
}

public static class UnitType
{
    public const int LongName = 0, Name = 0x10, Moves = 0x18, StandardSize = 0x1A;
    public const int Shots = 0x1C, Range = 0x1E;
    public const int Exposure = 0x20;   // to being shot at
    public const int RecruitPrice = 0x22;
    public const int Price = 0x24;      // each season
    public const int FieldStrength = 0x26;
    public const int Archers = 2;

    public static int At(int type) => Addresses.UnitTypes + type * 0x28;
}

public static class Relation
{
    public const int Peace = 0, Trade = 1, Alliance = 2, War = 3;   // negative: too soon after a break
}

/// <summary>Map cells hold a terrain code, or the sign of what stands there.</summary>
public static class MapCode
{
    public const int FirstLand = 2, LastLand = 11;      // 0 is sea and 1 a storm
    public const int FirstCity = 20, LastCity = 99;
    public const int FirstArmy = 200, LastArmy = 247;
    public const int FirstFleet = 300, LastFleet = 347;

    public static bool IsLand(int code) => code is >= FirstLand and <= LastLand;
    public static bool IsCity(int code) => code is >= FirstCity and <= LastCity;
    public static bool IsArmy(int code) => code is >= FirstArmy and <= LastArmy;
    public static bool IsFleet(int code) => code is >= FirstFleet and <= LastFleet;
}

/// <summary>A unit on the battle map. Units 0 to 19 are the attacker's, 20 to 39 the defender's.</summary>
public static class BattleUnit
{
    public const int X = 0, Y = 2, Label = 4, Type = 6, Troops = 8, Quality = 0xA, Morale = 0xC, Moves = 0xE, Shots = 0x10;
    public const int Target = 0x12;     // the unit it attacks when the turn ends, or -1
    public const int Name = 0x14;
    public const int Count = 40, Bytes = 0x2C;

    public static int At(int u) => Addresses.BattleUnits + u * Bytes;
}
