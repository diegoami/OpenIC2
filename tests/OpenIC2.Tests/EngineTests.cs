using OpenIC2.Engine;
using Xunit;

namespace OpenIC2.Tests;

/// <summary>Checks on invented data. Whether the engine matches the original is for harness/m1.py.</summary>
public class EngineTests
{
    private static GameMemory Sample()
    {
        var m = new GameMemory();
        new Random(1).NextBytes(m.Image);
        m.SetI16(Addresses.ArmyCount, 3);
        m.SetI16(Addresses.FleetCount, 2);
        m.SetI16(Addresses.LastNews, 4);
        m.SetU8(Addresses.InBattle, 1);
        return m;
    }

    private static byte[] Save(GameMemory m, WindowPlacement window = default)
    {
        var file = new MemoryStream();
        GameFiles.SaveGame(m, file, window);
        return file.ToArray();
    }

    [Theory]
    [InlineData(1, 0x5E00 + 0x10000 + 0x2C5C + 2 + 3 * 0x290 + 2 + 2 * 0x1A + 0x4940 + 600 + 2 + 5 * 0x3D + 54 + 1 + 9 + 0x6E0 + 0x150)]
    [InlineData(0, 0x5E00 + 0x10000 + 0x2C5C + 2 + 3 * 0x290 + 2 + 2 * 0x1A + 0x4940 + 600 + 2 + 5 * 0x3D + 54 + 1)]
    public void A_saved_game_loads_and_saves_unchanged(byte inBattle, int length)
    {
        GameMemory m = Sample();
        m.SetU8(Addresses.InBattle, inBattle);
        var window = new WindowPlacement(-4, 7, 480, 640);
        byte[] first = Save(m, window);
        Assert.Equal(length, first.Length);

        var other = new GameMemory();
        Assert.Equal(window, GameFiles.LoadGame(other, new MemoryStream(first)));
        Assert.Equal(first, Save(other, window));
        Assert.Equal(-1, other.I16(Addresses.SelectedArmy));
    }

    [Theory]
    [InlineData(Addresses.ArmyCount, 201)]
    [InlineData(Addresses.FleetCount, 101)]
    [InlineData(Addresses.LastNews, 40)]
    public void A_count_larger_than_its_table_is_refused(int count, int value)
    {
        // The original would write past the table; the port must not.
        int limit = value - 1;
        GameMemory m = Sample();
        m.SetI16(count, limit);
        byte[] good = Save(m);
        GameFiles.LoadGame(new GameMemory(), new MemoryStream(good));

        int at = Addresses.MapBytes + Addresses.CitiesBytes;
        if (count != Addresses.ArmyCount) at += 2 + 3 * Addresses.ArmyBytes;
        if (count == Addresses.LastNews) at += 2 + 2 * Addresses.FleetBytes + 0x4940 + 600;
        Assert.Equal(limit, BitConverter.ToInt16(good, at));
        BitConverter.GetBytes((short)value).CopyTo(good, at);
        Assert.Throws<InvalidDataException>(() => GameFiles.LoadGame(new GameMemory(), new MemoryStream(good)));
    }

    [Fact]
    public void A_short_file_leaves_the_rest_of_the_state_alone()
    {
        var m = new GameMemory();
        m.SetI16(Addresses.Year, 123);
        GameFiles.LoadGame(m, new MemoryStream([1, 2, 3]));
        Assert.Equal(3, m.U8(Addresses.Map + 2));
        Assert.Equal(123, m.I16(Addresses.Year));
    }

    [Fact]
    public void Random_follows_the_Delphi_sequence()
    {
        var m = new GameMemory();
        Assert.Equal(0, DelphiRandom.Next(m, 100));           // seed 0 -> 1
        Assert.Equal(1u, m.U32(Addresses.RandomSeed));
        Assert.Equal(3, DelphiRandom.Next(m, 100));           // seed 1 -> 0x08088406
        Assert.Equal(0x08088406u, m.U32(Addresses.RandomSeed));
    }

    [Fact]
    public void An_unknown_season_is_refused()
    {
        var m = new GameMemory();
        for (int i = 0; i < Addresses.StormCentreCount * 2; i++) m.SetI16(Addresses.StormCentres + i * 2, 50);
        m.SetI16(Addresses.Season, 4);
        Assert.Throws<InvalidDataException>(() => new Game(m, new NoGameEvents()).MoveStorms());
    }
}
