using System.Text;
using OpenIC2.Engine;
using Xunit;

namespace OpenIC2.Tests;

/// <summary>The end of a turn on a small invented world. Whether it matches the original is for harness/m2.py.</summary>
public class WeekTests
{
    private readonly GameMemory m = new();

    private readonly Game game;

    public WeekTests()
    {
        game = new Game(m, new NoGameEvents());
        for (int i = 0; i < Addresses.StormCentreCount * 2; i++) m.SetI16(Addresses.StormCentres + i * 2, 50);
        for (int i = 0; i < 4; i++)
        {
            Encoding.ASCII.GetBytes($"S{i}").CopyTo(m.At(Addresses.Seasons + i * 10, 2));
            m.SetI16(Addresses.Seasons + i * 10 + 8, 50);
        }
        for (int n = 0; n < Addresses.NationCount; n++)
        {
            m.SetU8(Nation.At(n), (byte)('A' + n));
            m.SetI16(Nation.At(n) + Nation.Capital, -1);
            for (int i = 0; i < Addresses.LeaderNamesPerNation; i++)
                m.SetU8(Addresses.LeaderNames + (n * Addresses.LeaderNamesPerNation + i) * Addresses.LeaderNameBytes, (byte)('a' + i));
        }
        for (int c = 0; c < City.Count; c++)
        {
            m.SetI16(City.At(c) + City.X, 100 + c / 20);
            m.SetI16(City.At(c) + City.Y, 100 + c % 20);
            m.SetI16(City.At(c) + City.Population, 10);
            m.SetI16(City.At(c) + City.MaxPopulation, 10);
            m.SetI16(City.At(c) + City.Loyalty, 90);
            m.SetI16(Nation.At(0) + Nation.CityList + c * 2, c);
        }
        m.SetI16(Nation.At(0) + Nation.Cities, City.Count);
        m.SetI16(Nation.At(0) + Nation.Unity, 600);
        m.SetI16(Addresses.Week, 1);
        m.SetI16(Addresses.Year, 270);
        m.SetI16(Addresses.LastNews, -1);
    }

    private string News(int line) => Encoding.ASCII.GetString(m.At(Addresses.News + line * Addresses.NewsBytes, Addresses.NewsBytes)).Split('\0')[0];

    [Fact]
    public void A_year_has_four_seasons_of_six_turns()
    {
        for (int i = 0; i < 24; i++) game.AdvanceCalendar();
        Assert.Equal((1, 0, 269), (m.I16(Addresses.Week), m.I16(Addresses.Season), m.I16(Addresses.Year)));
        Assert.Equal("Week  1      S0      269BC", News(m.I16(Addresses.LastNews)));
    }

    [Fact]
    public void The_news_keeps_its_last_forty_lines()
    {
        for (int i = 0; i < 30; i++) game.AdvanceCalendar();
        Assert.Equal(39, m.I16(Addresses.LastNews));
        Assert.StartsWith("Week  ", News(39));
        Assert.Equal(" ", News(38));
    }

    [Fact]
    public void Peace_after_war_brings_a_pause()
    {
        game.SetRelation(1, 2, Relation.War);
        game.SetRelation(1, 2, Relation.Peace);
        Assert.Equal(-18, m.I16(Nation.At(2) + Nation.Relations + 1 * 2));
    }

    [Fact]
    public void An_attack_brings_in_the_allies_of_the_victim()
    {
        game.SetRelation(2, 3, Relation.Alliance);
        game.SetRelation(1, 2, Relation.War);
        Assert.Equal(Relation.War, m.I16(Nation.At(3) + Nation.Relations + 1 * 2));
        Assert.Equal("B declares war on D.", News(m.I16(Addresses.LastNews)));
    }

    [Fact]
    public void An_unhappy_city_returns_to_its_own_people()
    {
        m.SetI16(Nation.At(4) + Nation.Unity, 500);
        m.SetI16(City.At(7) + City.Allegiance, 4);
        m.SetI16(City.At(7) + City.Loyalty, 0);
        m.SetI16(Addresses.Week, 11);
        game.AdvanceCalendar();
        Assert.Equal(4, m.I16(City.At(7) + City.Owner));
        Assert.Equal(90, m.I16(City.At(7) + City.Loyalty));
        Assert.Equal((City.Count - 1, 1), (m.I16(Nation.At(0) + Nation.Cities), m.I16(Nation.At(4) + Nation.Cities)));
        Assert.Equal(7, m.I16(Nation.At(4) + Nation.CityList));
        Assert.Equal(8, m.I16(Nation.At(0) + Nation.CityList + 7 * 2));
    }

    [Theory]
    [InlineData(true, false, 1, "Dacia is conquered by A.")]
    [InlineData(true, true, 1, "Dacia is conquered by A.")]
    [InlineData(true, true, 2, "Dacia is conquered by A.")]
    [InlineData(false, false, 1, null)]
    [InlineData(false, true, 1, "A conquers Dacia.")]
    public void The_news_reports_a_conquest_when_the_last_town_falls(bool fix, bool capture, int towns, string? notice)
    {
        const int firstTown = 7, dacia = 10;
        int loser = Nation.At(dacia), winner = Nation.At(0);
        "Dacia"u8.CopyTo(m.At(loser + Nation.Name, 5));
        m.SetI16(loser + Nation.Unity, 500);
        m.SetI16(loser + Nation.Cities, towns);
        m.SetI16(winner + Nation.Cities, City.Count - towns);
        for (int c = firstTown + towns; c < City.Count; c++)
            m.SetI16(winner + Nation.CityList + (c - towns) * 2, c);
        for (int i = 0; i < towns; i++)
        {
            int c = firstTown + i;
            m.SetI16(loser + Nation.CityList + i * 2, c);
            m.SetI16(City.At(c) + City.Owner, dacia);
            m.SetI16(City.At(c) + City.Loyalty, 0);
        }
        game.Fixes = fix ? Fixes.ConquestNews : Fixes.None;

        if (capture)
        {
            m.SetI16(loser + Nation.Capital, firstTown);
            m.SetI16(Addresses.ArmyCount, 1);
            m.SetI16(Army.At(0) + Army.X, 99);
            m.SetI16(Army.At(0) + Army.Y, 107);
            m.SetI16(Army.At(0) + Army.Morale, 99);
            m.SetI16(Army.UnitAt(0, 0) + Unit.Troops, 5000);
            game.AttackCity(0, firstTown);
        }
        else
        {
            m.SetI16(Addresses.Week, 11);
            game.AdvanceCalendar();
        }

        Assert.Equal(0, m.I16(City.At(firstTown) + City.Owner));
        Assert.Equal(0, m.I16(loser + Nation.Unity));
        string[] reports = [.. game.NewsLines.Where(line => line.Contains("conquer", StringComparison.Ordinal))];
        Assert.Equal(notice is null ? [] : new[] { notice }, reports);
    }
}
