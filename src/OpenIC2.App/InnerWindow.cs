using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace OpenIC2.App;

/// <summary>A window inside the main window: it can be moved by its title, and some change their size at any edge or corner.</summary>
public sealed class InnerWindow : Border
{
    public const double TitleHeight = 18, Frame = 3;
    /// <summary>How close to the edge the mouse has to be, a little more than the visible frame, and the least size of an inside.</summary>
    private const double Reach = 7, Least = 60;
    private readonly TextBlock title = new() { Foreground = Brushes.White, FontWeight = FontWeight.Bold, FontSize = 12, Margin = new Thickness(4, 1) };
    private readonly bool canResize;
    private Point? from;
    private Rect before;
    private (int X, int Y) edge;                // -1 for left or top, 1 for right or bottom, 0 for neither; both 0 while the window moves

    /// <summary>The player drags an edge, and later lets go of it. The new size is that of the inside.</summary>
    public event Action? Resizing, Resized;

    public InnerWindow(string caption, Control inside, bool canResize = false)
    {
        Title = caption;
        Inside = inside;
        this.canResize = canResize;
        Background = Look.Face;
        var bar = new Border { Background = Look.Title, Height = TitleHeight, Child = title };
        bar.PointerPressed += (_, e) => Start(e, (0, 0));
        var content = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto"), Children = { bar, inside } };
        Grid.SetRow(inside, 1);
        Child = new Bevel { Background = Look.Face, Child = new Border { Padding = new Thickness(Frame), Child = content } };
        // Before anything inside gets the mouse, because scroll bars and maps reach up to the frame.
        AddHandler(PointerPressedEvent, (_, e) =>
        {
            if (EdgeAt(e.GetPosition(this)) is var at && at != (0, 0)) Start(e, at);
        }, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, Drag, RoutingStrategies.Tunnel);
        PointerExited += (_, _) =>
        {
            if (from is null) Cursor = null;
        };
        AddHandler(PointerReleasedEvent, (_, e) =>
        {
            if (from is null) return;
            from = null;
            e.Pointer.Capture(null);
            e.Handled = true;
            if (edge == (0, 0)) return;
            Resized?.Invoke();
            Hold();
        }, RoutingStrategies.Tunnel);
    }

    public Control Inside { get; }
    public string Title { get => title.Text ?? ""; set => title.Text = value; }

    /// <summary>Where the window lies on the desk.</summary>
    public Point Place
    {
        get => new(Canvas.GetLeft(this), Canvas.GetTop(this));
        set => Look.At(this, value.X, value.Y);
    }

    private (int X, int Y) EdgeAt(Point p)
    {
        if (!canResize) return (0, 0);
        int Side(double at, double length, double reach) => at < reach ? -1 : at >= length - reach ? 1 : 0;
        int x = Side(p.X, Bounds.Width, Reach), y = Side(p.Y, Bounds.Height, Reach);
        // Near a corner a wider part of the edge counts as the corner.
        if (y != 0 && x == 0) x = Side(p.X, Bounds.Width, 2 * Reach);
        if (x != 0 && y == 0) y = Side(p.Y, Bounds.Height, 2 * Reach);
        return (x, y);
    }

    private static StandardCursorType Shape((int X, int Y) edge) => edge switch
    {
        (0, _) => StandardCursorType.SizeNorthSouth,
        (_, 0) => StandardCursorType.SizeWestEast,
        (-1, -1) => StandardCursorType.TopLeftCorner,
        (1, -1) => StandardCursorType.TopRightCorner,
        (-1, 1) => StandardCursorType.BottomLeftCorner,
        _ => StandardCursorType.BottomRightCorner,
    };

    private void Start(PointerPressedEventArgs e, (int X, int Y) at)
    {
        if (Parent is not Canvas on) return;
        (edge, from) = (at, e.GetPosition(on));
        before = new Rect(Place, new Size(Inside.Width, Inside.Height));
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    private void Drag(object? sender, PointerEventArgs e)
    {
        if (from is not { } start)
        {
            (int X, int Y) near = EdgeAt(e.GetPosition(this));
            Cursor = near == (0, 0) ? null : new Cursor(Shape(near));
            return;
        }
        if (Parent is not Canvas on) return;
        Vector moved = e.GetPosition(on) - start;
        e.Handled = true;
        if (edge == (0, 0))
        {
            Place = new Point(Math.Clamp(before.X + moved.X, 40 - Bounds.Width, on.Bounds.Width - 40),
                Math.Clamp(before.Y + moved.Y, 0, Math.Max(0, on.Bounds.Height - TitleHeight)));
            return;
        }
        // The title stays on the desk.
        double y = edge.Y < 0 ? Math.Max(moved.Y, -before.Y) : moved.Y;
        Inside.Width = Math.Max(Least, before.Width + moved.X * edge.X);
        Inside.Height = Math.Max(Least, before.Height + y * edge.Y);
        Hold();
        Resizing?.Invoke();
    }

    /// <summary>Keeps the opposite edge where it was, also when the inside takes another size than asked for.</summary>
    private void Hold() => Place = new Point(edge.X < 0 ? before.X + before.Width - Inside.Width : before.X, edge.Y < 0 ? before.Y + before.Height - Inside.Height : before.Y);
}
