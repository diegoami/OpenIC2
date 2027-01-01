using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace OpenIC2.App;

/// <summary>The strategist's activity and the game's own news, side by side while watching.</summary>
public sealed class WatchLogs : Grid
{
    private readonly Log bot = new("Bot log");
    private readonly Log news = new("News");

    public WatchLogs()
    {
        ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star) { MinWidth = 72 });
        ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star) { MinWidth = 72 });
        GridSplitter divider = Divider(vertical: true);
        SetColumn(divider, 1);
        SetColumn(news, 2);
        Children.AddRange([bot, divider, news]);
    }

    public IReadOnlyList<string> BotLines => bot.Lines;
    public IReadOnlyList<string> NewsLines => news.Lines;

    internal void Say(string line) => bot.Add(line.Trim());
    internal void ShowNews(IReadOnlyList<string> lines) => news.Show(lines);

    internal void Clear()
    {
        bot.Clear();
        news.Clear();
    }

    internal static GridSplitter Divider(bool vertical)
    {
        var splitter = new GridSplitter
        {
            ResizeDirection = vertical ? GridResizeDirection.Columns : GridResizeDirection.Rows,
            ResizeBehavior = GridResizeBehavior.PreviousAndNext,
            Width = vertical ? 6 : double.NaN,
            Height = vertical ? double.NaN : 6,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Background = Look.Shadow,
        };
        string label = vertical ? "Resize log widths" : "Resize log height";
        ToolTip.SetTip(splitter, label);
        AutomationProperties.SetName(splitter, label);
        return splitter;
    }

    private sealed class Log : DockPanel
    {
        private readonly ObservableCollection<string> lines = [];
        private readonly ListBox list;
        private bool scrollPending;

        public Log(string name)
        {
            var title = new TextBlock { Text = name, Padding = new Thickness(6, 3), FontWeight = FontWeight.Bold, Background = Look.Face };
            list = new ListBox { ItemsSource = lines, Background = Brushes.White, FontSize = Look.SmallLetterSize };
            ScrollViewer.SetVerticalScrollBarVisibility(list, ScrollBarVisibility.Visible);
            ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Visible);
            ScrollViewer.SetAllowAutoHide(list, false);
            AutomationProperties.SetName(list, name);
            SetDock(title, Dock.Top);
            Children.AddRange([title, list]);
        }

        public IReadOnlyList<string> Lines => lines;

        public void Add(string line)
        {
            FollowIfAtEnd();
            lines.Add(line);
        }

        public void Show(IReadOnlyList<string> items)
        {
            if (lines.SequenceEqual(items)) return;
            FollowIfAtEnd();
            int shared = Math.Min(lines.Count, items.Count);
            for (int i = 0; i < shared; i++)
                if (lines[i] != items[i]) lines[i] = items[i];
            while (lines.Count > items.Count) lines.RemoveAt(lines.Count - 1);
            for (int i = shared; i < items.Count; i++) lines.Add(items[i]);
        }

        public void Clear()
        {
            lines.Clear();
            if (list.Scroll is ScrollViewer scroll) scroll.Offset = default;
        }

        private void FollowIfAtEnd()
        {
            if (scrollPending) return;
            double offset = list.Scroll?.Offset.Y ?? 0;
            if (list.Scroll is ScrollViewer existing && existing.Extent.Height - existing.Viewport.Height - offset > 1) return;
            scrollPending = true;
            Dispatcher.UIThread.Post(() =>
            {
                scrollPending = false;
                if (list.Scroll is ScrollViewer scroll && scroll.Offset.Y >= offset - 1)
                    scroll.Offset = new Vector(scroll.Offset.X, Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height));
            }, DispatcherPriority.Background);
        }
    }
}
