using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenIC2.App;
using OpenIC2.Original;
using Xunit;

namespace OpenIC2.Tests;

/// <summary>
/// Parts of the window, on invented designs and without a screen. The whole program needs the original's files; src/OpenIC2.AppCheck plays it.
/// </summary>
public class WindowTests
{
    private const uint Black = 0xFF000000, White = 0xFFFFFFFF, Red = 0xFFFF0000;

    private static FormObject Object(string type, string name, Dictionary<string, object?>? properties = null, params FormObject[] parts) =>
        new(type, name, properties ?? [], parts);

    private static Picture Points(int width, params uint[] points) => new(width, points.Length / width, points);

    /// <summary>Everything about windows has to run on one thread, with one application.</summary>
    private static void OnScreen(Action test)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                AppBuilder.Configure<OpenApp>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
                    .With(new FontManagerOptions { DefaultFamilyName = Look.BundledLetters }).SetupWithoutStarting();
                test();
            }
            catch (Exception e)
            {
                error = e;
            }
        });
        thread.Start();
        thread.Join();
        if (error is not null) throw new InvalidOperationException(error.ToString(), error);
    }

    [Fact]
    public void PaintingFollowsTheOldRasterOperations()
    {
        uint[] Result(Blend blend)
        {
            var surface = new Surface(2, 1);
            surface.Draw(Points(2, White, Red), 0, 0);
            surface.Draw(Points(2, Black, White), 0, 0, blend);
            return surface.Picture.Points;
        }
        Assert.Equal([Black, White], Result(Blend.Copy));
        Assert.Equal([Black, Red], Result(Blend.And));
        Assert.Equal([White, Red], Result(Blend.MergePaint));
        Assert.Equal([White, 0xFF00FFFF], Result(Blend.Invert));
        Assert.Equal([Black, 0xFF00FFFF], Result(Blend.Erase));
    }

    [Fact]
    public void PicturesAreStretchedCutOffAndRecoloured()
    {
        var surface = new Surface(4, 1);
        surface.Draw(Points(2, Red, 0), -2, 0, 6, 1, recolour: _ => White);         // the second half is see-through
        Assert.Equal([White, 0u, 0u, 0u], surface.Picture.Points);
    }

    [Fact]
    public void MapWindowsKeepWholeSquaresAndTheWorldsShape()
    {
        Assert.Equal((271, 301), UnitMapView.Fit(100, 100));
        Assert.Equal((32 * 12 + 15, 32 * 10 + 45), UnitMapView.Fit(32 * 12 + 40, 32 * 10 + 50));
        Assert.Equal((320, 170), AreaMapView.Fit(10, 10));
        Assert.Equal((640, 310), AreaMapView.Fit(640, 900));
    }

    [Fact]
    public void AWindowIsBuiltFromItsDesign() => OnScreen(() =>
    {
        var pressed = new List<string>();
        var view = new FormView(Object("TForm", "Harbour", new() { ["ClientWidth"] = 200, ["ClientHeight"] = 100 },
            Object("TLabel", "ships", new() { ["Caption"] = "&Ships", ["Left"] = 10, ["Width"] = 50, ["Height"] = 17, ["Alignment"] = "taCenter" }),
            Object("TButton", "ok", new() { ["Caption"] = "OK", ["Left"] = 10, ["Top"] = 30, ["Width"] = 60, ["Height"] = 25 }),
            Object("TUpDown", "more", new() { ["Width"] = 20, ["Height"] = 40 }),
            Object("TPanel", "row", new() { ["Caption"] = " Rome", ["Width"] = 100, ["Height"] = 25 }, Object("TCheckBox", "human", new() { ["Width"] = 20, ["Height"] = 17 })),
            Object("TOpenDialog", "file")));
        view.On("ok", () => pressed.Add("ok"));
        view.Part<Arrows>("more").Pressed += down => pressed.Add(down ? "down" : "up");
        var window = new Window { Content = view };
        window.Show();
        view.Part<Button>("ok").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        view.Part<Arrows>("more").Press(down: true);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(["down", "ok"], pressed);              // an order waits until its click is over

        // The window is brought up to date after the whole order, and a press that waited while a question came up is forgotten.
        pressed.Clear();
        view.Done += () => pressed.Add("done");
        Button ok = view.Part<Button>("ok");
        ok.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        ok.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        view.Covered = () => true;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(["ok", "done"], pressed);
        Assert.Equal((200, 100, "Ships"), (view.Width, view.Height, view.Label("ships")));
        view.SetLabel("ships", "12");
        Assert.Equal("12", view.Label("ships"));
        Assert.True(view.Has("human") && !view.Has("file"));
        Assert.Throws<InvalidDataException>(() => view.Part<Button>("ships"));
        Assert.True(window.CaptureRenderedFrame() is not null);

        var information = new InformationView { Width = 200, Height = 64 };
        window.Content = information;
        information.Show(["a", "b", "c", "d", "e", "f"], news: true);
        Assert.True(information.ShowsNews);
        information.Show(["Nation -Rome", "   ( Gaul )"], news: false);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(2, information.Lines.Count);
        CheckWatchLogs(window);
        window.Close();
    });

    private static void CheckWatchLogs(Window window)
    {
        window.Width = 560;
        window.Height = 300;
        var logs = new WatchLogs();
        window.Content = logs;
        window.UpdateLayout();
        string longLine = new('X', 120);
        for (int i = 0; i < 80; i++) logs.Say($"Bot entry {i} {longLine}");
        logs.ShowNews([.. Enumerable.Range(0, 40).Select(i => $"News {i} {longLine}")]);
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(80, logs.BotLines.Count);
        Assert.StartsWith("Bot entry 0 ", logs.BotLines[0]);
        Assert.StartsWith("News 39 ", logs.NewsLines[^1]);
        var lists = logs.GetVisualDescendants().OfType<ListBox>().ToArray();
        Assert.Equal(2, lists.Length);
        foreach (ListBox list in lists)
        {
            var scroll = Assert.IsType<ScrollViewer>(list.Scroll);
            Assert.Equal(ScrollBarVisibility.Visible, scroll.HorizontalScrollBarVisibility);
            Assert.Equal(ScrollBarVisibility.Visible, scroll.VerticalScrollBarVisibility);
            Assert.True(scroll.Offset.Y > 0);
            Assert.True(scroll.Extent.Width > scroll.Viewport.Width);
        }

        var botScroll = Assert.IsType<ScrollViewer>(lists[0].Scroll);
        botScroll.Offset = new Vector(25, 16);
        logs.Say("A new action");
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(new Vector(25, 16), botScroll.Offset);

        GridSplitter divider = Assert.Single(logs.Children.OfType<GridSplitter>());
        double width = lists[0].Bounds.Width;
        Point handle = divider.TranslatePoint(new Point(divider.Bounds.Width / 2, divider.Bounds.Height / 2), window)!.Value;
        Point moved = handle + new Vector(40, 0);
        window.MouseDown(handle, MouseButton.Left, RawInputModifiers.None);
        window.MouseMove(moved, RawInputModifiers.LeftMouseButton);
        window.MouseUp(moved, MouseButton.Left, RawInputModifiers.None);
        window.UpdateLayout();
        Assert.True(lists[0].Bounds.Width > width);
    }

    [Fact]
    public void AFolderWithoutTheOriginalIsExplained()
    {
        string folder = Directory.CreateTempSubdirectory("openic2").FullName;
        try
        {
            Assert.Contains("Imperial Conquest 2.exe", Assert.Throws<InvalidDataException>(() => OriginalFiles.Open(folder)).Message);
            File.WriteAllText(Path.Combine(folder, "IMPERIAL CONQUEST 2.EXE"), "no program");
            Assert.Contains("Imperial Conquest 2.dat", Assert.Throws<InvalidDataException>(() => OriginalFiles.Open(folder)).Message);
            File.WriteAllText(Path.Combine(folder, "imperial conquest 2.DAT"), "no data");
            Assert.Throws<InvalidDataException>(() => OriginalFiles.Open(folder));
            Assert.Throws<InvalidDataException>(() => OriginalFiles.Open(Path.Combine(folder, "nowhere")));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void ASoundSaysHowLongItIs()
    {
        string file = Path.GetTempFileName(), damaged = Path.GetTempFileName();
        try
        {
            using (var w = new BinaryWriter(File.Create(file)))
            {
                w.Write("RIFF----WAVEfmt "u8);
                w.Write(16);
                w.Write((short)1);
                w.Write((short)1);
                w.Write(8000);
                w.Write(16000);
                w.Write((short)2);
                w.Write((short)16);
                w.Write("odd "u8);
                w.Write(3);
                w.Write(0);                 // three bytes and one to make them even
                w.Write("data"u8);
                w.Write(4000);
                w.Write(new byte[4000]);
            }
            File.WriteAllText(damaged, "RIFF");
            Assert.Equal(TimeSpan.FromSeconds(0.25), Sounds.Length(file));
            Assert.Equal(TimeSpan.Zero, Sounds.Length(damaged));
            Assert.Equal(TimeSpan.Zero, Sounds.Length(null));
        }
        finally
        {
            File.Delete(file);
            File.Delete(damaged);
        }
    }

    [Fact]
    public void SettingsSurviveAndDamagedOnesAreForgotten()
    {
        string folder = Directory.CreateTempSubdirectory("openic2").FullName, file = Path.Combine(folder, "deeper", "settings.json");
        try
        {
            Assert.Equal(new Settings(), Settings.Load(file));
            new Settings("a folder", 2).Save(file);
            Assert.Equal(new Settings("a folder", 2), Settings.Load(file));
            new Settings(Speed: 0, Fixes: OpenIC2.Engine.Fixes.Shots, FastBattles: true, ComputerBattlesOnMap: true).Save(file);
            Assert.True(Settings.Load(file) is { FastBattles: true, ComputerBattlesOnMap: true });
            Assert.Equal((0, OpenIC2.Engine.Fixes.Shots), (Settings.Load(file).Speed, Settings.Load(file).Fixes));
            File.WriteAllText(file, """{"Folder":"old","Scale":2}""");          // from before there were speeds
            Assert.Equal((1, 2, false), (Settings.Load(file).Speed, Settings.Load(file).Scale, Settings.Load(file).FastBattles));
            File.WriteAllText(file, "{");
            Assert.Equal(new Settings(), Settings.Load(file));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void ASoundFileIsReadPastPartsItDoesNotKnow()
    {
        byte[] format = [1, 0, 1, 0, 0x44, 0xAC, 0, 0, 0x88, 0x58, 1, 0, 2, 0, 16, 0], samples = [1, 2, 3, 4];
        byte[] Part(string name, byte[] inside, int size) => [.. System.Text.Encoding.ASCII.GetBytes(name), .. BitConverter.GetBytes(size), .. inside];
        byte[] start = [.. "RIFF"u8, 0, 0, 0, 0, .. "WAVE"u8, .. Part("junk", [9, 9, 9, 0], 3), .. Part("fmt ", format, 16)];
        var read = WindowsVoices.Find([.. start, .. Part("data", samples, 4)]);
        Assert.Equal(format, read!.Value.Format);
        Assert.Equal(samples, read.Value.Data);
        Assert.Equal(samples, WindowsVoices.Find([.. start, .. Part("data", samples, 400)])!.Value.Data);       // cut short
        Assert.Null(WindowsVoices.Find(start));
        Assert.Null(WindowsVoices.Find([]));
    }
}
