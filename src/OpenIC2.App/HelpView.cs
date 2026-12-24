using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using OpenIC2.Original;

namespace OpenIC2.App;

/// <summary>The original's help: a list of topics, and the text of one.</summary>
public sealed class HelpView : DockPanel
{
    private readonly ListBox list = new() { Width = 170 };
    private readonly StackPanel page = new() { Margin = new Thickness(10, 6), Spacing = 6 };
    private readonly ScrollViewer scroll;
    private readonly HelpTopic[] topics;
    private readonly Stack<HelpTopic> before = [];
    private HelpTopic? shown;

    public HelpView(HelpFile help, Action close)
    {
        topics = [.. help.Topics.Where(t => t.Title.Trim().Length > 0 && t.Paragraphs.Count > 0)];
        list.ItemsSource = topics.Select(t => t.Title).ToArray();
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedIndex >= 0 && topics[list.SelectedIndex] != shown) Show(topics[list.SelectedIndex]);
        };
        var back = new Button { Content = "Back", Width = 70, Height = 24 };
        back.Click += (_, _) =>
        {
            if (before.Count > 0) Show(before.Pop(), remember: false);
        };
        var end = new Button { Content = "Close", Width = 70, Height = 24 };
        end.Click += (_, _) => close();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(4), Children = { back, end } };
        scroll = new ScrollViewer { Content = page, Background = Brushes.White };
        SetDock(buttons, Dock.Top);
        SetDock(list, Dock.Left);
        Children.AddRange([buttons, list, scroll]);
        (Width, Height) = (620, 440);
    }

    /// <summary>The title of the topic on show.</summary>
    public string Topic => shown?.Title ?? "";

    public void Show(HelpTopic topic, bool remember = true)
    {
        if (shown is not null && remember && shown != topic) before.Push(shown);
        shown = topic;
        page.Children.Clear();
        foreach (HelpParagraph paragraph in topic.Paragraphs) page.Children.Add(Block(paragraph));
        scroll.Offset = default;
        list.SelectedIndex = Array.IndexOf(topics, topic);
        if (list.SelectedIndex >= 0) list.ScrollIntoView(list.SelectedIndex);
    }

    private Control Block(HelpParagraph paragraph)
    {
        var text = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(paragraph.Indent, 0, 0, 0),
            TextAlignment = paragraph.Centred ? TextAlignment.Center : TextAlignment.Left };
        foreach (HelpRun run in paragraph.Runs)
        {
            if (run.Picture is not null)
            {
                Image picture = Look.Image(run.Picture);
                if (run.Target is not null) Link(picture, run.Target);
                text.Inlines!.Add(new InlineUIContainer(picture));
            }
            else if (run.Target is not null)
            {
                var link = new TextBlock { Text = run.Text, Foreground = Brushes.Green, TextDecorations = TextDecorations.Underline, FontSize = Points(run) };
                Link(link, run.Target);
                text.Inlines!.Add(new InlineUIContainer(link));
            }
            else
            {
                var colour = Color.FromUInt32(0xFF000000 | run.Colour);
                text.Inlines!.Add(new Run(run.Text) { FontWeight = run.Bold ? FontWeight.Bold : FontWeight.Normal, FontSize = Points(run),
                    Foreground = new SolidColorBrush(run.Colour is 0 or 0x010100 ? Colors.Black : colour) });
            }
        }
        return text;
    }

    private static double Points(HelpRun run) => run.Size > 0 ? Math.Round(run.Size * 96 / 72) : Look.LetterSize;

    private void Link(Control on, HelpTopic target)
    {
        on.Cursor = new Cursor(StandardCursorType.Hand);
        on.PointerPressed += (_, _) => Show(target);
    }
}

public sealed partial class MainView
{
    private readonly Canvas helpLayer = new();
    private HelpFile? help;

    /// <summary>The open help, if any.</summary>
    public HelpView? Help => helpLayer.Children is [InnerWindow { Inside: HelpView view }] ? view : null;

    /// <summary>Opens the help on the topic of a window's number, or on the introduction. It can stay open next to everything else.</summary>
    public void ShowHelp(int number = 1)
    {
        if (help is null)
        {
            try
            {
                help = files.Help is { } path ? new HelpFile(File.ReadAllBytes(path)) : throw new InvalidDataException("There is no \"Imperial Conquest 2.hlp\" in the original's folder.");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                Notice(e.Message);
                return;
            }
        }
        if (Help is null)
        {
            var window = new InnerWindow("Imperial Conquest 2 help", new HelpView(help, helpLayer.Children.Clear), canResize: true);
            helpLayer.Children.Add(Look.At(window, Math.Max(0, desk.Bounds.Width - 660), 60));
        }
        if ((help.ForNumber(number) ?? help.ForNumber(1) ?? help.Topics.FirstOrDefault()) is { } topic) Help!.Show(topic);
    }

    /// <summary>The number of the window in front.</summary>
    private int HelpNumber() => Modal is { Inside: FormView form } ? form.Form.Number("HelpContext", 1) : battle is not null ? 4 : 1;
}
