using OpenIC2.Engine;
using Xunit;

namespace OpenIC2.Tests;

/// <summary>What the windows show, on an invented world. Whether it matches the original is for harness/m6.py.</summary>
public class WindowTextTests
{
    private readonly GameMemory m = new();
    private readonly Game game;

    /// <summary>Two nations, A and B, with a city each, and an army of A.</summary>
    public WindowTextTests()
    {
        game = new Game(m, new NoGameEvents());
        for (int n = 0; n < Addresses.NationCount; n++) m.SetI16(Nation.At(n) + Nation.Conqueror, 1);
        for (int c = 0; c < City.Count; c++) m.SetI16(City.At(c) + City.Owner, -1);
        for (int n = 0; n < 2; n++)
        {
            m.SetU8(Nation.At(n), (byte)('A' + n));
            m.SetI16(Nation.At(n) + Nation.Unity, 700);
            m.SetI16(Nation.At(n) + Nation.Capital, n);
            m.SetI32(Nation.At(n) + Nation.Treasury, -1234);
            int city = City.At(n);
            m.SetU8(city, (byte)('x' + n));
            m.SetI16(city + City.X, 100 + n * 10);
            m.SetI16(city + City.Y, 50);
            m.SetI16(city + City.Owner, n);
            m.SetI16(city + City.Population, 40);
            m.SetI16(city + City.MaxPopulation, 80);
            m.SetI16(city + City.Tribute, 25);
            m.SetI16(city + City.Fort, 1030);
            m.SetI16(Addresses.Map + (100 + n * 10) * Addresses.MapColumnBytes + 100, MapCode.FirstCity + 17);
        }
        m.SetI16(Addresses.ArmyCount, 1);
        m.SetI16(Army.At(0) + Army.X, 101);
        m.SetI16(Army.At(0) + Army.Y, 50);
        m.SetI16(Army.UnitAt(0, 0) + Unit.Troops, 2500);
        m.SetI16(Addresses.Map + 101 * Addresses.MapColumnBytes + 100, MapCode.FirstArmy + 16);
    }

    [Fact]
    public void ForeignCitiesTellLess()
    {
        game.ShowCity(100, 50);
        Assert.Equal("City -x  (capital of A)", game.InformationLines[0]);
        Assert.Equal("Population -40,000    (50%)", game.InformationLines[3]);
        Assert.Equal("Fortification -30%  (under construction)", game.InformationLines[5]);
        Assert.EndsWith("talents", game.InformationLines[6]);
        game.ShowCity(110, 50);
        Assert.Equal("Tribute -moderate", game.InformationLines[6]);
        Assert.Equal(" ", game.InformationLines[7]);
    }

    [Fact]
    public void ANationsReportHasItsRelations()
    {
        game.ShowNation(0);
        Assert.Equal(27, game.InformationLines.Count);
        Assert.Equal("Treasury -- 1,234 talents", game.InformationLines[8]);
        Assert.Equal("B  -", game.InformationLines[12]);
        Assert.Equal("   (  conquerred by B )", game.InformationLines[13]);
        Assert.Equal(12, game.BalanceSheet().Count);
    }

    [Fact]
    public void SquaresShowTheirPictures()
    {
        Assert.Equal(new Tile(TileSet.Towns, 1, -1), game.TileAt(100, 50));
        Assert.Equal(new Tile(TileSet.Armies, 1, 0), game.TileAt(101, 50));
        Assert.Equal(new Tile(TileSet.Terrain, 0, -1), game.TileAt(0, 0));
    }

    [Fact]
    public void TheMapScrollsNoFurtherThanItsEdge()
    {
        game.ScrollMap(400, 400, 271, 301);
        Assert.Equal((311, 131), (m.I16(Nation.At(0) + Nation.MapX), m.I16(Nation.At(0) + Nation.MapY)));
        game.CentreMap(0, 30, 320, 170, 271, 301);
        Assert.Equal((0, 0), (m.I16(Nation.At(0) + Nation.MapX), m.I16(Nation.At(0) + Nation.MapY)));
    }

    [Fact]
    public void MarksChangeColourAndAreRemembered()
    {
        var marks = new AreaMap(game);
        Assert.Equal([new MapMark(100, 50, 0, false)], marks.Show(0));
        Assert.Equal([new MapMark(100, 50, 1, true)], marks.Show(1));
        game.SelectNation(1);
        Assert.Equal([new MapMark(100, 50, 0, false), new MapMark(100, 50, 1, true)], marks.Repaint());
        for (int i = 0; i < 60; i++) marks.Show(2);
        Assert.Equal(50, marks.Drawn.Count);
    }

    [Fact]
    public void ANewPlayerStartsWithoutDebts()
    {
        game.SetLeaders(["Hannibal", .. new string?[15]]);
        Assert.True(game.AnyHuman);
        Assert.Equal(("Hannibal", 0, 96), (game.LeaderOf(0), m.I32(Nation.At(0) + Nation.Treasury), m.I16(Nation.At(0) + Nation.MapX)));
        Assert.Equal(-1234, m.I32(Nation.At(1) + Nation.Treasury));
    }
}
