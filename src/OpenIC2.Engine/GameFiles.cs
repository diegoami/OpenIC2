using static OpenIC2.Engine.Addresses;

namespace OpenIC2.Engine;

/// <summary>Position and client size of the main window, which the original stores in every save.</summary>
public readonly record struct WindowPlacement(short Left, short Top, short Height, short Width);

/// <summary>The original's data file and saved games.</summary>
public static class GameFiles
{
    /// <summary>Loads the scenario data file, original 0x4481A0.</summary>
    public static void LoadData(GameMemory m, Stream file)
    {
        var f = new Transfer(m, file, writing: false);
        f.Block(Map, MapBytes);
        f.Block(Cities, CitiesBytes);
        for (int i = 0; i < 15; i++) f.Block(Armies + i * ArmyBytes, ArmyBytes);
        m.SetI16(ArmyCount, 15);
        for (int i = 0; i < 2; i++) f.Block(Fleets + i * FleetBytes, FleetBytes);
        m.SetI16(FleetCount, 2);
        for (int i = 0; i < NationCount; i++)
        {
            int n = Nations + i * NationBytes;
            f.Block(n, 0xB);
            f.Block(n + 0x26, 0x20);
            f.Block(n + 0x46, 2);
            f.Block(n + 0x48, 0x29C);
            f.Block(n + 0x2E4, 0x140);
            f.Block(n + 0x430, 4);
            m.Copy(n + 0x430, n + 0x434, 4);
            f.Block(n + 0x438, 4);
            m.Copy(n + 0x438, n + 0x43C, 4);
            f.Block(n + 0x440, 2);
            f.Block(n + 0x442, 2);
            f.Block(n + 0x444, 2);
            f.Block(n + 0x446, 2);
            m.Copy(n + 0x446, n + 0x448, 2);
            f.Block(n + 0x44A, 2);
            f.Block(n + 0x44C, 2);
            f.Block(n + 0x44E, 2);
        }
        ReadOnlySpan<(int Address, int Length)> tables =
        [
            (UnitTypes, 200), (0x479078, 0x28), (0x4790A0, 10), (0x4790AC, 0xE8), (0x479194, 0x150),
            (0x4792E4, 0xA8), (0x47938C, 0x6E), (0x4793FC, 0x6E), (0x47946C, 0x32), (0x4794A0, 0x28),
            (0x4794C8, 0x1E), (0x4794E8, 0x40), (0x479528, 0x18), (StormCentres, 0x50), (0x49CC94, 0x410),
            (MercenaryTemplates, 0xBC4), (LeaderNames, 0x1380), (News, 0x988),
        ];
        foreach (var (address, length) in tables) f.Block(address, length);
    }

    /// <summary>Loads a saved game, original 0x4487C4, and returns the window placement it asks for.</summary>
    /// <exception cref="InvalidDataException">
    /// A record count exceeds its table. The original does not check and overwrites whatever follows.
    /// </exception>
    public static WindowPlacement LoadGame(GameMemory m, Stream file)
    {
        TransferGame(new Transfer(m, file, writing: false));
        m.JointAlliance = ReadJointAlliance(file);
        m.SetI16(SelectedArmy, -1);
        m.SetI16(SelectedFleet, -1);
        return new(m.I16(WindowLeft), m.I16(WindowTop), m.I16(WindowHeight), m.I16(WindowWidth));
    }

    /// <summary>Saves the game, original 0x4484D0. Like the original, it also clears the current selection.</summary>
    public static void SaveGame(GameMemory m, Stream file, WindowPlacement window)
    {
        m.SetI16(WindowLeft, window.Left);
        m.SetI16(WindowTop, window.Top);
        m.SetI16(WindowHeight, window.Height);
        m.SetI16(WindowWidth, window.Width);
        TransferGame(new Transfer(m, file, writing: true));
        if (m.JointAlliance is { } pair)
        {
            file.Write(JointAllianceTrailer);
            file.WriteByte((byte)pair.First);
            file.WriteByte((byte)pair.Second);
        }
        m.SetI16(SelectedArmy, -1);
        m.SetI16(SelectedFleet, -1);
    }

    private static ReadOnlySpan<byte> JointAllianceTrailer => "OpenIC2-JointAlliance-1"u8;

    private static PairScenario? ReadJointAlliance(Stream file)
    {
        Span<byte> trailer = stackalloc byte[JointAllianceTrailer.Length];
        if (file.ReadAtLeast(trailer, trailer.Length, throwOnEndOfStream: false) != trailer.Length
            || !trailer.SequenceEqual(JointAllianceTrailer)) return null;
        int first = file.ReadByte(), second = file.ReadByte();
        return PairScenario.All.FirstOrDefault(pair => pair.First == first && pair.Second == second);
    }

    /// <summary>The original's loader and saver visit the same blocks in the same order.</summary>
    private static void TransferGame(Transfer f)
    {
        f.Block(Map, MapBytes);
        f.Block(Cities, CitiesBytes);
        f.Block(ArmyCount, 2);
        f.Records(Armies, ArmyBytes, f.Memory.I16(ArmyCount), ArmyCapacity, "armies");
        f.Block(FleetCount, 2);
        f.Records(Fleets, FleetBytes, f.Memory.I16(FleetCount), FleetCapacity, "fleets");
        f.Block(Nations, NationCount * NationBytes);
        f.Records(Mercenaries, MercenaryBytes, MercenaryCount, MercenaryCount, "mercenaries");
        f.Block(LastNews, 2);
        f.Records(News, NewsBytes, f.Memory.I16(LastNews) + 1, NewsCapacity, "news lines");
        f.Block(SeatOrder, 0x20);
        f.Block(PendingOffer, 4);
        f.Block(CurrentNation, 2);
        f.Block(CurrentSeat, 2);
        f.Block(Week, 2);
        f.Block(Year, 2);
        f.Block(Season, 2);
        f.Block(WindowLeft, 8);
        f.Block(InBattle, 1);
        if (f.Memory.U8(InBattle) == 0) return;
        f.Block(BattleWords, 2);
        f.Block(BattleWords + 2, 2);
        f.Block(BattleWords + 4, 2);
        f.Block(BattleFlag, 1);
        f.Block(BattleWords + 6, 2);
        f.Block(BattleUnits, BattleUnitsBytes);
        f.Block(BattleGrid, BattleGridBytes);
    }

    private sealed class Transfer(GameMemory memory, Stream file, bool writing)
    {
        public GameMemory Memory => memory;

        /// <summary>Moves one block. A file that ends early leaves the rest unchanged, as in the original.</summary>
        public void Block(int address, int length)
        {
            Span<byte> block = memory.At(address, length);
            if (writing) file.Write(block);
            else file.ReadAtLeast(block, length, throwOnEndOfStream: false);
        }

        public void Records(int address, int size, int count, int capacity, string what)
        {
            if (count > capacity) throw new InvalidDataException($"{count} {what}: the game has room for {capacity}.");
            for (int i = 0; i < count; i++) Block(address + i * size, size);
        }
    }
}
