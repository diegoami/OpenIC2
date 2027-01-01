using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using OpenIC2.Engine;
using OpenIC2.Original;

namespace OpenIC2.App;

/// <summary>The unit map: squares of 32 points, with scroll bars and the buttons for what is selected.</summary>
public sealed class UnitMapView : DockPanel
{
    private const int Square = 32, Buttons = 30, Bar = 15;
    private static readonly string[] Lists = ["TerrainList", "Cities1List", "Cities2List", "Cities3List", "Cities4List", "CapitalsList", "ArmiesList", "FleetsList"];
    private readonly Picture[][] pictures;
    private readonly Image image = Look.PointByPoint(new Image { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top });
    private readonly ScrollBar across = NewBar(Orientation.Horizontal, Addresses.MapWidth), down = NewBar(Orientation.Vertical, Addresses.MapHeight);
    private bool painting;

    /// <summary>A square was clicked, with the right button or not.</summary>
    public event Action<int, int, bool>? Clicked;

    public UnitMapView(FormObject form)
    {
        pictures = [.. Lists.Select(name => Picture.FromImageList(form.Part(name)))];
        Tools = new FormView(new FormObject("", "buttons", new Dictionary<string, object?>(), form.Part("Panel1").Parts)) { Height = Buttons, HorizontalAlignment = HorizontalAlignment.Left };
        SetDock(Tools, Dock.Top);
        SetDock(down, Dock.Right);
        SetDock(across, Dock.Bottom);
        Children.AddRange([Tools, down, across, image]);
        across.Scroll += (_, _) => Paint();
        down.Scroll += (_, _) => Paint();
        image.PointerPressed += (_, e) =>
        {
            Point p = e.GetPosition(image);
            bool right = e.GetCurrentPoint(image).Properties.IsRightButtonPressed;
            (int x, int y) = (m!.I16(Nation0 + Nation.MapX) + (int)p.X / Square, m.I16(Nation0 + Nation.MapY) + (int)p.Y / Square);
            Look.Later(() => Clicked?.Invoke(x, y, right));
        };
        PointerWheelChanged += (_, e) =>
        {
            across.Value -= e.Delta.X * 3;
            down.Value -= e.Delta.Y * 3;
            Paint();
        };
    }

    /// <summary>The map now shows another part of the world, or the same once more.</summary>
    public event Action? Painted;

    /// <summary>The buttons, by the original's names.</summary>
    public FormView Tools { get; }
    public Game? Game { get; set; }
    private GameMemory? m;
    public GameMemory? Memory { get => m; set => m = value; }
    public MapSelection? Selection { get; set; }
    /// <summary>Squares with a frame around them, to be noticed. Not in the original.</summary>
    public IReadOnlyList<(int X, int Y)> Framed { get; set; } = [];
    /// <summary>The picture last painted.</summary>
    public Picture? Shown { get; private set; }
    private int Nation0 => Nation.At(m!.I16(Addresses.CurrentNation));
    internal (int Nation, int X, int Y)? OpponentView { get; set; }
    internal (int X, int Y) Origin => OpponentView is { } view ? (view.X, view.Y) : (m!.I16(Nation0 + Nation.MapX), m.I16(Nation0 + Nation.MapY));
    internal int Columns => ((int)Width - Bar) / Square;
    internal int Rows => ((int)Height - Bar - Buttons) / Square;

    internal bool ContainsSquare((int X, int Y) point)
    {
        (int left, int top) = Origin;
        return point.X >= left && point.X < left + Columns && point.Y >= top && point.Y < top + Rows;
    }

    private static ScrollBar NewBar(Orientation orientation, int squares) => new()
    {
        Orientation = orientation, Maximum = squares - 1, SmallChange = 1, LargeChange = 10, Visibility = ScrollBarVisibility.Visible, AllowAutoHide = false,
        Width = orientation == Orientation.Vertical ? Bar : double.NaN, Height = orientation == Orientation.Vertical ? double.NaN : Bar,
    };

    /// <summary>Whole squares only, and at least eight each way, as in original 0x446354.</summary>
    public static (int Width, int Height) Fit(double width, double height) =>
        (Math.Max(8, (int)(width - Bar) / Square) * Square + Bar, Math.Max(8, (int)(height - Bar - Buttons) / Square) * Square + Bar + Buttons);

    /// <summary>Goes to the place kept in the game.</summary>
    public void Restore()
    {
        if (m is null) return;
        across.Value = m.I16(Nation0 + Nation.MapX);
        down.Value = m.I16(Nation0 + Nation.MapY);
        Paint();
    }

    public void Paint() => Paint(marked: true);

    /// <param name="marked">Whether the selected square carries its mark.</param>
    public void Paint(bool marked)
    {
        if (Game is null || m is null || painting) return;
        painting = true;
        if (OpponentView is null)
        {
            Game.ScrollMap((int)across.Value, (int)down.Value, (int)Width, (int)Height);
            (across.Value, down.Value) = Origin;
        }
        (int left, int top) = Origin;
        int columns = Columns, rows = Rows;
        var surface = new Surface(columns * Square, rows * Square);
        for (int x = 0; x < columns; x++)
            for (int y = 0; y < rows; y++)
                if (left + x < Addresses.MapWidth && top + y < Addresses.MapHeight && Game.TileAt(left + x, top + y) is { } tile)
                    surface.Draw(pictures[(int)tile.Set][tile.Picture], x * Square, y * Square, Blend.Copy, tile.Nation < 0 ? null : Colours(tile.Nation));
        if (marked && Selection is { X: >= 0 } s) surface.Draw(pictures[0][12], (s.X - left) * Square, (s.Y - top) * Square, Blend.Erase);
        foreach ((int x, int y) in Framed) Frame(surface, (x - left) * Square, (y - top) * Square);
        Show(surface);
        painting = false;
        Painted?.Invoke();
    }

    /// <summary>A red frame with a white edge around a square, so that it stands out from any ground.</summary>
    private static void Frame(Surface surface, int x, int y)
    {
        for (int i = 0; i < 5; i++)
        {
            uint colour = i is 0 or 4 ? 0xFFFFFFFF : 0xFFFF0000;
            int from = i - 5, size = Square + 2 * (5 - i);
            surface.Fill(x + from, y + from, size, 1, colour);
            surface.Fill(x + from, y + from + size - 1, size, 1, colour);
            surface.Fill(x + from, y + from, 1, size, colour);
            surface.Fill(x + from + size - 1, y + from, 1, size, colour);
        }
    }

    private void Show(Surface surface)
    {
        Shown = surface.Picture;
        image.Source = Surface.ToBitmap(Shown);
        (image.Width, image.Height) = (Shown.Width, Shown.Height);
    }

    /// <summary>Purple, white and blue stand for a nation's three colours, original 0x44A6C8.</summary>
    public Func<uint, uint> Colours(int nation)
    {
        uint Of(int i)
        {
            uint c = m!.U32(Nation.At(nation) + Nation.Colours + i * 4);
            return 0xFF000000 | (c & 0xFF) << 16 | c & 0xFF00 | c >> 16 & 0xFF;
        }
        (uint ground, uint figure, uint shade) = (Of(0), Of(1), Of(2));
        return point => (point & 0xFFFFFF) switch { 0x800080 => ground, 0xFFFFFF => figure, 0x0000FF => shade, _ => point };
    }

    /// <summary>Clicks a square as the player would.</summary>
    public void Click(int x, int y, bool rightButton = false) => Clicked?.Invoke(x, y, rightButton);

    /// <summary>Shows the buttons for what is selected, original 0x4460A8 to original 0x446268.</summary>
    public void ShowTools(bool army, bool fleet, bool city, bool armyAboard = false)
    {
        string[] armies = ["sb_supplyarmy", "sb_recruitmercs", "sb_transferunit", "sb_splitarmy", "sb_joinarmies", "sb_changeunit", "sb_disbandarmy"],
            fleets = ["sb_supplyfleet", "sb_repairfleet", "sb_transferships", "sb_splitfleet", "sb_joinfleets", "sb_scuttle"];
        int first = armyAboard ? 0x99 : 3;
        for (int i = 0; i < armies.Length; i++) Place(armies[i], army || armyAboard, first + i * 24);
        for (int i = 0; i < fleets.Length; i++) Place(fleets[i], fleet, 3 + i * 24);
        Place("sb_fortifycity", city, 3);
        Place("sb_cancel", army || fleet || city, army ? 0xAE : city ? 0x1E : armyAboard ? 0x144 : 0x96);
        void Place(string name, bool visible, int left)
        {
            var button = Tools.Part<Button>(name);
            button.IsVisible = visible;
            Canvas.SetLeft(button, left);
        }
    }
}

/// <summary>The area map: the whole world, with marks and a frame around what the unit map shows.</summary>
public sealed class AreaMapView : DockPanel
{
    private const int Buttons = 30;
    private readonly Picture[] maps, points;
    private readonly Image image = Look.PointByPoint(new Image { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top });
    private Surface? surface;

    /// <summary>A click, in points from the upper left corner of the inside.</summary>
    public event Action<int, int>? Clicked;

    public AreaMapView(FormObject form)
    {
        (maps, points) = (Picture.FromImageList(form.Part("MapsList")), Picture.FromImageList(form.Part("PointsList")));
        Tools = new FormView(new FormObject("", "buttons", new Dictionary<string, object?>(), form.Part("Panel1").Parts)) { Height = Buttons, HorizontalAlignment = HorizontalAlignment.Left };
        SetDock(Tools, Dock.Top);
        Children.AddRange([Tools, image]);
        image.PointerPressed += (_, e) =>
        {
            Point p = e.GetPosition(image);
            Look.Later(() => Clicked?.Invoke((int)p.X, (int)p.Y + Buttons));
        };
    }

    public FormView Tools { get; }
    public GameMemory? Memory { get; set; }
    public AreaMap? Marks { get; set; }
    public Picture? Shown { get; private set; }
    /// <summary>The unit map, whose frame is shown.</summary>
    public UnitMapView? UnitMap { get; set; }

    /// <summary>The larger side gives way, as in original 0x43E00C, so that the world keeps its shape.</summary>
    public static (int Width, int Height) Fit(double width, double height)
    {
        int w = Math.Max(Addresses.MapWidth, (int)width), h = Math.Max(Addresses.MapHeight, (int)height - Buttons);
        if (h * 100 / Addresses.MapHeight < w * 100 / Addresses.MapWidth) w = h * Addresses.MapWidth / Addresses.MapHeight;
        else if (w * 100 / Addresses.MapWidth < h * 100 / Addresses.MapHeight) h = w * Addresses.MapHeight / Addresses.MapWidth;
        return (w, h + Buttons);
    }

    /// <summary>Paints the world and all marks once more.</summary>
    public void Paint()
    {
        if (Memory is null || Marks is null) return;
        surface = new Surface((int)Width, (int)Height - Buttons);
        frame = null;
        int viewer = UnitMap?.OpponentView?.Nation ?? Memory.I16(Addresses.CurrentNation);
        bool coloured = Memory.U8(Nation.At(viewer) + Nation.ColouredAreaMap) != 0;
        surface.Draw(maps[coloured ? 0 : 1], 0, 0, surface.Picture.Width, surface.Picture.Height);
        PaintFrame();
        Add(Marks.Repaint());
    }

    /// <summary>Adds marks, original 0x43E114, also on top of the frame.</summary>
    public void Add(IEnumerable<MapMark> marks)
    {
        if (surface is null) return;
        (int w, int h) = (surface.Picture.Width, surface.Picture.Height);
        foreach (MapMark k in marks)
            surface.Draw(points[k.Picture], w * (k.X - 4) / Addresses.MapWidth, h * (k.Y - 4) / Addresses.MapHeight, w * 8 / Addresses.MapWidth,
                h * 8 / Addresses.MapHeight, k.White ? Blend.MergePaint : Blend.And);
        Show();
    }

    private (int X, int Y, int Width, int Height)? frame;

    /// <summary>
    /// The part of the world on the unit map, original 0x43E760. It inverts the points below, so painting it once more takes it away. Marks made in
    /// between leave a trace, as they do in the original.
    /// </summary>
    public void PaintFrame()
    {
        if (surface is null || Memory is null || UnitMap is null) return;
        (int w, int h) = (surface.Picture.Width, surface.Picture.Height);
        (int left, int top) = UnitMap.Origin;
        Invert();
        frame = (w * left / Addresses.MapWidth, h * top / Addresses.MapHeight,
            (int)UnitMap.Width / 32 * w / Addresses.MapWidth + 1, (int)UnitMap.Height / 32 * h / Addresses.MapHeight);
        Invert();
        Show();
        void Invert()
        {
            if (frame is { } f) surface.Draw(points[9], f.X, f.Y, f.Width, f.Height, Blend.Invert);
        }
    }

    private void Show()
    {
        if (surface is null) return;
        Shown = surface.Picture;
        image.Source = Surface.ToBitmap(Shown);
        (image.Width, image.Height) = (Shown.Width, Shown.Height);
    }

    public void Click(int x, int y) => Clicked?.Invoke(x, y);
}
