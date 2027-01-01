using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace OpenIC2.App;

/// <summary>Strategist controls in the main toolbar.</summary>
public sealed class WatchBar : StackPanel
{
    private static readonly Geometry PlayIcon = Geometry.Parse("M 4,2 L 13,8 4,14 Z");
    private static readonly Geometry PauseIcon = Geometry.Parse("M 4,2 H 7 V 14 H 4 Z M 9,2 H 12 V 14 H 9 Z");

    public WatchBar()
    {
        Orientation = Orientation.Horizontal;
        VerticalAlignment = VerticalAlignment.Center;
        Spacing = 2;
        Margin = new Thickness(3, 0, 5, 0);
        Children.AddRange([Wait, OneTurn, TakeOver]);
        Children.AddRange(Speeds.Select(speed => speed.Button));
        Children.Add(FastBattles);
        ShowPause(false);
    }

    public Button Wait { get; } = MakeButton("Wait", null);
    public Button OneTurn { get; } = MakeButton("One turn", Icon(Geometry.Parse("M 2,2 L 11,8 2,14 Z M 12,2 H 14 V 14 H 12 Z")));
    public Button TakeOver { get; } = MakeButton("I take over", Icon(Geometry.Parse("M 8,1 A 3,3 0 1 1 8,7 A 3,3 0 1 1 8,1 Z M 2,15 V 13 A 6,5 0 0 1 14,13 V 15 Z")));
    public Button FastBattles { get; } = MakeButton("Fast battles", Icon(Geometry.Parse("M 9,1 L 3,9 H 7 L 6,15 13,6 H 9 Z")));

    public IReadOnlyList<(int Factor, Button Button)> Speeds { get; } =
    [
        (1, MakeButton("As in 1996", "1×")),
        (2, MakeButton("Twice as fast", "2×")),
        (4, MakeButton("Four times as fast", "4×")),
        (0, MakeButton("Without pauses", Icon(Geometry.Parse("M 1,3 L 7,8 1,13 Z M 8,3 L 14,8 8,13 Z")))),
    ];

    internal TextBlock Status { get; } = new()
    {
        IsVisible = false, Margin = new Thickness(6, 0), VerticalAlignment = VerticalAlignment.Center,
        TextTrimming = TextTrimming.CharacterEllipsis, FontSize = Look.SmallLetterSize, FontWeight = FontWeight.Bold,
    };

    public string Title
    {
        set
        {
            Status.Text = value;
            ToolTip.SetTip(Status, value);
        }
    }

    public void ShowPause(bool waiting)
    {
        Wait.Content = Icon(waiting ? PlayIcon : PauseIcon);
        Label(Wait, waiting ? "Go on" : "Wait");
    }

    public void ShowSpeed(int speed, bool fastBattles)
    {
        foreach (var (factor, button) in Speeds) button.Classes.Set("chosen", factor == speed);
        FastBattles.Classes.Set("chosen", fastBattles);
    }

    private static PathIcon Icon(Geometry shape) => new() { Data = shape, Width = 14, Height = 14 };

    private static Button MakeButton(string label, object? content)
    {
        var button = new Button { Content = content, Width = 24, Height = 23 };
        Label(button, label);
        return button;
    }

    private static void Label(Button button, string label)
    {
        ToolTip.SetTip(button, label);
        AutomationProperties.SetName(button, label);
    }
}
