using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using OpenIC2.Original;

namespace OpenIC2.App;

/// <summary>Two small buttons, one above the other, to raise and lower a number.</summary>
public sealed class Arrows : Grid
{
    /// <summary>True for down.</summary>
    public event Action<bool>? Pressed;

    public Arrows()
    {
        RowDefinitions = new RowDefinitions("*,*");
        foreach (bool down in (bool[])[false, true])
        {
            var button = new RepeatButton { Content = new TextBlock { Text = down ? "▼" : "▲", FontSize = 8 }, HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch, Focusable = false };
            button.Click += (_, _) => Pressed?.Invoke(down);
            SetRow(button, down ? 1 : 0);
            Children.Add(button);
        }
    }

    public void Press(bool down) => Pressed?.Invoke(down);
}

/// <summary>The inside of one of the original's windows, built from its design. Parts are found by the names they have there.</summary>
public sealed class FormView : Canvas
{
    private readonly Dictionary<string, Control> parts = [];

    public FormView(FormObject form)
    {
        Form = form;
        Width = form.Number("ClientWidth", form.Number("Width"));
        Height = form.Number("ClientHeight", form.Number("Height"));
        Background = Look.Face;
        foreach (FormObject part in form.Parts) Add(this, part);
    }

    public FormObject Form { get; }

    public T Part<T>(string name) where T : Control => parts.TryGetValue(name, out Control? c) && c is T part
        ? part : throw new InvalidDataException($"The window {Form.Name} has no {typeof(T).Name} {name}.");

    public bool Has(string name) => parts.ContainsKey(name);

    public IEnumerable<Control> All() => parts.Values;

    public string Label(string name) => Part<TextBlock>(name).Text ?? "";

    public void SetLabel(string name, string text) => Part<TextBlock>(name).Text = text;

    /// <summary>What to do when a button is pressed.</summary>
    public void On(string name, Action action) => Part<Button>(name).Click += (_, _) => Do(action);

    /// <summary>Whether another window must be answered first. A press that was already waiting is then forgotten, as in the original.</summary>
    public Func<bool> Covered { get; set; } = () => false;

    /// <summary>An action has ended, together with all questions it asked.</summary>
    public event Action? Done;

    /// <summary>Does something after the click that caused it.</summary>
    public void Do(Action action) => Look.Later(() =>
    {
        if (Covered()) return;
        action();
        Done?.Invoke();
    });

    private void Add(Canvas on, FormObject o)
    {
        Control? c = Make(o);
        if (c is null) return;
        c.Width = o.Number("Width");
        c.Height = o.Number("Height");
        c.IsVisible = o.Flag("Visible", true);
        Look.At(c, o.Number("Left"), o.Number("Top"));
        ToolTip.SetTip(c, o.Text("Hint") is { Length: > 0 } hint ? hint : null);
        on.Children.Add(c);
        parts[o.Name] = c;
    }

    private Control? Make(FormObject o)
    {
        switch (o.Class)
        {
            case "TLabel":
                // Labels are as wide as their text was in the original's font; a little more does no harm.
                return new TextBlock
                {
                    Text = Caption(o), ClipToBounds = false, Padding = new Thickness(0, Look.Drop, 0, 0), TextAlignment = o.Text("Alignment") switch
                    {
                        "taCenter" => TextAlignment.Center,
                        "taRightJustify" => TextAlignment.Right,
                        _ => TextAlignment.Left,
                    },
                    FontSize = Size(o), FontWeight = Weight(o),
                };
            case "TButton": return new Button { Content = Caption(o), FontSize = Size(o), IsCancel = o.Flag("Cancel", false), IsDefault = o.Flag("Default", false) };
            case "TSpeedButton":
                Picture glyph = Picture.FromGlyph(o);
                return new Button { Content = Look.Image(glyph.Part(0, 0, glyph.Width / o.Number("NumGlyphs", 1), glyph.Height)), Focusable = false };
            case "TBevel": return new Bevel { Sunken = true };
            case "TRadioButton": return new RadioButton { Content = Caption(o), FontSize = Size(o), GroupName = null };
            case "TCheckBox": return new CheckBox { Content = Caption(o), FontSize = Size(o) };
            case "TEdit": return new TextBox { MaxLength = o.Number("MaxLength"), Padding = new Thickness(2, 0), MinHeight = 0, FontSize = Size(o),
                VerticalContentAlignment = VerticalAlignment.Center };
            case "TListBox": return new ListBox { SelectionMode = o.Flag("MultiSelect", false) ? SelectionMode.Multiple : SelectionMode.Single, FontSize = Size(o) };
            case "TUpDown": return new Arrows();
            case "TTrackBar": return new Slider { Minimum = o.Number("Min"), Maximum = o.Number("Max", 10), TickFrequency = 1, IsSnapToTickEnabled = true, TickPlacement = TickPlacement.BottomRight };
            case "TPanel" or "TGroupBox":
                var inside = new Canvas();
                foreach (FormObject part in o.Parts) Add(inside, part);
                if (o.Class == "TPanel" && Caption(o) is { Length: > 0 } text) inside.Children.Insert(0, Look.At(new TextBlock { Text = text, FontSize = Size(o), Padding = new Thickness(0, Look.Drop, 0, 0) }, 0, 3));
                var box = new Bevel { Sunken = o.Class == "TGroupBox" || o.Text("BorderStyle") == "bsSingle", Child = inside, Background = Look.Face };
                parts[o.Name + " inside"] = inside;
                return box;
            default: return null;       // dialogs of Windows, picture lists, menus and scroll bars are made elsewhere
        }
    }

    private static string Caption(FormObject o) => o.Text("Caption").Replace("&", "");
    private static double Size(FormObject o) => o.Number("Font.Height", (int)-Look.LetterSize) is < 0 and var height ? -height : Look.LetterSize;
    private static FontWeight Weight(FormObject o) => o.Properties.GetValueOrDefault("Font.Style") is string[] style && style.Contains("fsBold") ? FontWeight.Bold : FontWeight.Normal;
}
