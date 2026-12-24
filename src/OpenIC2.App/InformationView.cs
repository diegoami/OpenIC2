using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace OpenIC2.App;

/// <summary>The information window: lines of text, 16 points each. Up to a line's first '-' is one column, the rest another.</summary>
public sealed class InformationView : DockPanel
{
    public const int LineHeight = 16;
    private const int SecondColumn = 100;
    private readonly ScrollBar down = new() { Orientation = Orientation.Vertical, Width = 15, SmallChange = 1, LargeChange = 10, Visibility = ScrollBarVisibility.Visible, AllowAutoHide = false };
    private readonly Paper paper;

    public InformationView()
    {
        paper = new Paper(this);
        SetDock(down, Dock.Right);
        Children.AddRange([down, paper]);
        down.Scroll += (_, _) => paper.InvalidateVisual();
        PointerWheelChanged += (_, e) =>
        {
            down.Value -= e.Delta.Y * 3;
            paper.InvalidateVisual();
        };
    }

    public IReadOnlyList<string> Lines { get; private set; } = [];

    /// <summary>The news read from the end, everything else from the start.</summary>
    public bool ShowsNews { get; private set; }

    public void Show(IReadOnlyList<string> lines, bool news)
    {
        bool stay = !news && !ShowsNews;
        (Lines, ShowsNews) = (lines, news);
        int fit = Math.Max(1, (int)(Height / LineHeight));
        down.Maximum = Math.Max(0, lines.Count - fit);
        down.ViewportSize = fit;
        down.IsVisible = lines.Count > fit;
        down.Value = news ? down.Maximum : stay ? Math.Min(down.Value, down.Maximum) : 0;
        paper.InvalidateVisual();
    }

    private sealed class Paper : Control
    {
        private readonly InformationView view;

        private static string Piece(string line, int from, int to) => line.Length <= from ? "" : line[from..Math.Min(to, line.Length)];

        public Paper(InformationView view)
        {
            this.view = view;
            ClipToBounds = true;
        }

        public override void Render(DrawingContext context)
        {
            context.FillRectangle(Brushes.White, new Rect(Bounds.Size));
            for (int i = 0; i < view.Lines.Count; i++)
            {
                string line = view.Lines[i];
                bool table = !view.ShowsNews && view.Lines[0].StartsWith("Unit moves", StringComparison.Ordinal);
                double y = (i - (int)view.down.Value) * LineHeight;
                // A nation that has been conquered.
                IBrush colour = !view.ShowsNews && line.StartsWith("   (", StringComparison.Ordinal) ? Brushes.Red : Brushes.Black;
                if (table && i > 0)             // the units' moves in a battle, original 0x43B2C0
                {
                    Write(Piece(line, 0, 27), 3);
                    Write(Piece(line, 27, 34), i == 1 ? 133 : 143);
                    Write(Piece(line, 34, 60), 193);
                    continue;
                }
                int split = table ? -1 : view.ShowsNews ? -1 : line.IndexOf('-');
                Write(split < 0 ? line : line[..split], 3);
                if (split >= 0) Write(line[(split + 1)..], 3 + SecondColumn);
                void Write(string text, double x) => context.DrawText(new FormattedText(text, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(Look.Letters), Look.SmallLetterSize, colour), new Point(x, y + Look.Drop));
            }
        }
    }
}
