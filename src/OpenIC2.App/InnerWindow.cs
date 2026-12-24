using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace OpenIC2.App;

/// <summary>A window inside the main window: it can be moved by its title, and some by a corner to change their size.</summary>
public sealed class InnerWindow : Border
{
    public const double TitleHeight = 18, Frame = 3;
    private readonly TextBlock title = new() { Foreground = Brushes.White, FontWeight = FontWeight.Bold, FontSize = 12, Margin = new Thickness(4, 1) };
    private Point? from;
    private bool resizing;

    /// <summary>The player has let go of the corner. The new size is that of the inside.</summary>
    public event Action? Resized;

    public InnerWindow(string caption, Control inside, bool canResize = false)
    {
        Title = caption;
        Inside = inside;
        Background = Look.Face;
        var bar = new Border { Background = Look.Title, Height = TitleHeight, Child = title };
        bar.PointerPressed += (_, e) => Start(e, false);
        var content = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto"), Children = { bar, inside } };
        Grid.SetRow(inside, 1);
        if (canResize)
        {
            var corner = new Border { Width = 12, Height = 12, Background = Brushes.Transparent, Cursor = new Cursor(StandardCursorType.BottomRightCorner),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, ZIndex = 1 };
            corner.PointerPressed += (_, e) => Start(e, true);
            Grid.SetRow(corner, 1);
            content.Children.Add(corner);
        }
        Child = new Bevel { Background = Look.Face, Child = new Border { Padding = new Thickness(Frame), Child = content } };
        PointerMoved += Drag;
        PointerReleased += (_, e) =>
        {
            if (from is null) return;
            from = null;
            e.Pointer.Capture(null);
            if (resizing) Resized?.Invoke();
        };
    }

    public Control Inside { get; }
    public string Title { get => title.Text ?? ""; set => title.Text = value; }

    /// <summary>The place of the inside, which is what saved games keep apart from the frame.</summary>
    public Point Place
    {
        get => new(Canvas.GetLeft(this), Canvas.GetTop(this));
        set => Look.At(this, value.X, value.Y);
    }

    private void Start(PointerPressedEventArgs e, bool resize)
    {
        if (Parent is not Canvas on) return;
        (resizing, from) = (resize, e.GetPosition(on));
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    private void Drag(object? sender, PointerEventArgs e)
    {
        if (from is not { } last || Parent is not Canvas on) return;
        Point now = e.GetPosition(on);
        if (resizing)
        {
            Inside.Width = Math.Max(60, Inside.Width + now.X - last.X);
            Inside.Height = Math.Max(60, Inside.Height + now.Y - last.Y);
        }
        else Place = new Point(Math.Clamp(Place.X + now.X - last.X, 40 - Bounds.Width, on.Bounds.Width - 40), Math.Clamp(Place.Y + now.Y - last.Y, 0, Math.Max(0, on.Bounds.Height - TitleHeight)));
        from = now;
    }
}
