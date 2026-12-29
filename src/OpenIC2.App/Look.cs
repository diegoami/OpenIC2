using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using OpenIC2.Original;

namespace OpenIC2.App;

/// <summary>Colours, edges and letters like those of the original's time.</summary>
public static class Look
{
    public static readonly IBrush Face = new SolidColorBrush(0xFFC0C0C0), Shadow = new SolidColorBrush(0xFF808080), Title = new SolidColorBrush(0xFF000080);

    /// <summary>The original's font where it is installed, otherwise a free one with letters of the same widths.</summary>
    public static readonly FontFamily Letters = new($"Book Antiqua, {BundledLetters}");
    public const string BundledLetters = "avares://OpenIC2/Fonts#TeX Gyre Pagella";
    public const double LetterSize = 13;

    /// <summary>The information window and the warnings at the end of a turn have letters of 9 points, original 0x43B394 and original 0x459828.</summary>
    public const double SmallLetterSize = 12;

    /// <summary>Windows leaves some room above the letters, which these fonts do not.</summary>
    public const double Drop = 2;

    public static Styles Styles =>
    [
        new Style(x => x.OfType<Button>())
        {
            Setters =
            {
                new Setter(TemplatedControl.TemplateProperty, new FuncControlTemplate<Button>((button, scope) => new Bevel
                {
                    Background = Face,
                    [!Bevel.SunkenProperty] = button[!Button.IsPressedProperty],
                    Child = new ContentPresenter
                    {
                        Name = "PART_ContentPresenter", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                        [!ContentPresenter.ContentProperty] = button[!ContentControl.ContentProperty],
                    }.RegisterInNameScope(scope),
                })),
            },
        },
        new Style(x => x.OfType<Button>().Class("down").Template().OfType<Bevel>()) { Setters = { new Setter(Bevel.SunkenProperty, true), new Setter(Visual.OpacityProperty, 0.6) } },
        new Style(x => x.OfType<Button>().Class("chosen")) { Setters = { new Setter(TemplatedControl.FontWeightProperty, FontWeight.Bold) } },
        new Style(x => x.OfType<Button>().Class("chosen").Template().OfType<Bevel>()) { Setters = { new Setter(Bevel.SunkenProperty, true) } },
        new Style(x => x.OfType<ListBoxItem>().Class(":selected").Template().OfType<ContentPresenter>())
        {
            Setters = { new Setter(ContentPresenter.BackgroundProperty, Title), new Setter(ContentPresenter.ForegroundProperty, Brushes.White) },
        },
        new Style(x => x.OfType<ListBox>()) { Setters = { new Setter(TemplatedControl.PaddingProperty, new Thickness(0)) } },
        new Style(x => x.OfType<RadioButton>()) { Setters = { new Setter(TemplatedControl.TemplateProperty, Tick<RadioButton>(true)) } },
        new Style(x => x.OfType<CheckBox>()) { Setters = { new Setter(TemplatedControl.TemplateProperty, Tick<CheckBox>(false)) } },
        new Style(x => x.OfType<Button>().Class(":disabled")) { Setters = { new Setter(Visual.OpacityProperty, 0.45) } },
        new Style(x => x.OfType<ListBoxItem>()) { Setters = { new Setter(TemplatedControl.PaddingProperty, new Thickness(2, Drop, 2, 0)), new Setter(Layoutable.HeightProperty, 16.0) } },
    ];

    /// <summary>A box or circle of 13 points that fits into the original's narrow rows.</summary>
    private static FuncControlTemplate<T> Tick<T>(bool round) where T : ToggleButton => new((button, _) => new Panel
    {
        Background = Brushes.Transparent,
        Children =
        {
            new Border
            {
                Width = 13, Height = 13, CornerRadius = new CornerRadius(round ? 7 : 0), Background = Brushes.White, BorderBrush = Shadow, BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
                Child = new Border
                {
                    Margin = new Thickness(2.5), CornerRadius = new CornerRadius(round ? 4 : 0), Background = Brushes.Black,
                    [!Visual.IsVisibleProperty] = button[!ToggleButton.IsCheckedProperty],
                },
            },
        },
    });

    public static Image Image(Picture p) => PointByPoint(new Image { Source = Surface.ToBitmap(p), Width = p.Width, Height = p.Height, Stretch = Stretch.Fill });

    public static T PointByPoint<T>(T control) where T : Visual
    {
        RenderOptions.SetBitmapInterpolationMode(control, BitmapInterpolationMode.None);
        return control;
    }

    /// <summary>
    /// Does something once the present click is over. An order can open a window and wait for it, and a click that is not over yet keeps its menu
    /// open and holds on to the mouse.
    /// </summary>
    public static void Later(Action action) => Avalonia.Threading.Dispatcher.UIThread.Post(action);

    public static T At<T>(T control, double left, double top) where T : Control
    {
        Canvas.SetLeft(control, left);
        Canvas.SetTop(control, top);
        return control;
    }
}

/// <summary>A raised or sunken edge around something.</summary>
public sealed class Bevel : Decorator
{
    public static readonly StyledProperty<bool> SunkenProperty = AvaloniaProperty.Register<Bevel, bool>(nameof(Sunken));
    static Bevel() => AffectsRender<Bevel>(SunkenProperty);
    public bool Sunken { get => GetValue(SunkenProperty); set => SetValue(SunkenProperty, value); }
    public IBrush? Background { get; init; }

    public override void Render(DrawingContext context)
    {
        double w = Bounds.Width, h = Bounds.Height;
        if (Background is not null) context.FillRectangle(Background, new Rect(0, 0, w, h));
        IBrush light = Sunken ? Look.Shadow : Brushes.White, dark = Sunken ? Brushes.White : Look.Shadow;
        context.FillRectangle(light, new Rect(0, 0, w, 1));
        context.FillRectangle(light, new Rect(0, 0, 1, h));
        context.FillRectangle(dark, new Rect(0, h - 1, w, 1));
        context.FillRectangle(dark, new Rect(w - 1, 0, 1, h));
    }
}
