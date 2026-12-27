using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Themes.Simple;

namespace OpenIC2.App;

public static class Program
{
    /// <summary>Arguments, all optional: --original FOLDER, --debug for the menu Fixes, and a saved game to open.</summary>
    [STAThread]
    public static int Main(string[] args) => BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<OpenApp>().UsePlatformDetect();
}

public sealed class OpenApp : Application
{
    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Light;
        Styles.Add(new SimpleTheme());
        Styles.AddRange(Look.Styles);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) desktop.MainWindow = new MainWindow(desktop.Args ?? [], Settings.DefaultFile);
        base.OnFrameworkInitializationCompleted();
    }
}

/// <summary>The window of the program. It first asks for the folder of the original, unless it knows it already.</summary>
public sealed class MainWindow : Window
{
    private readonly string settingsFile;
    private readonly string? save;
    private readonly bool debug;
    private bool mayClose;

    public MainWindow(string[] args, string settingsFile)
    {
        this.settingsFile = settingsFile;
        Title = "OpenIC2";
        Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://OpenIC2/Icon/OpenIC2.ico")));
        (Width, Height) = (1100, 760);
        Background = Look.Face;
        FontFamily = Look.Letters;
        FontSize = Look.LetterSize;
        WindowState = WindowState.Maximized;
        debug = args.Contains("--debug");
        args = [.. args.Where(a => a != "--debug")];
        int at = Array.IndexOf(args, "--original");
        string? folder = at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        save = args.Where((_, i) => at < 0 || (i != at && i != at + 1)).FirstOrDefault();
        Settings settings = Settings.Load(settingsFile);
        // Without the menu nobody could see or change a choice made in debug mode, or by a version in which no fix was the default.
        if (!debug) settings = settings with { Fixes = OpenIC2.Engine.Fixes.All };
        Start(folder ?? settings.Folder, settings);
    }

    private void Start(string? folder, Settings settings)
    {
        if (folder is null)
        {
            AskForFolder("OpenIC2 plays Imperial Conquest 2 (1996) with the files of the original, which you need to have. Choose the folder with \"Imperial Conquest 2.exe\".", settings);
            return;
        }
        OriginalFiles files;
        try
        {
            files = OriginalFiles.Open(folder);
        }
        catch (InvalidDataException e)
        {
            AskForFolder($"{e.Message}\n\nChoose the folder with \"Imperial Conquest 2.exe\".", settings);
            return;
        }
        settings = settings with { Folder = folder };
        settings.Save(settingsFile);
        var view = new MainView(files, settings, settingsFile, debug);
        Content = view;
        view.TitleChanged += title => Title = title.Replace("Imperial Conquest 2", "OpenIC2");
        view.QuitWanted += Close;
        Closing += (_, e) =>
        {
            if (mayClose) return;
            e.Cancel = true;                    // the question is asked inside the window, after this event
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (view.Modal is not null || !view.MayQuit()) return;
                mayClose = true;
                Close();
            });
        };
        Opened += (_, _) =>
        {
            view.Focus();
            if (!files.IsKnown) view.Notice("This is another version of the original than the one OpenIC2 was compared with. It may behave differently.");
            if (save is not null) view.LoadGame(save);
        };
        if (IsVisible) view.Focus();
    }

    private void AskForFolder(string text, Settings settings)
    {
        var choose = new Button { Content = "Choose folder...", Width = 140, Height = 28 };
        choose.Click += async (_, _) =>
        {
            var chosen = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "The folder of Imperial Conquest 2" });
            if (chosen is [var folder] && folder.TryGetLocalPath() is { } path) Start(path, settings);
        };
        Content = new StackPanel { Width = 460, Spacing = 20, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            Children = { new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }, choose } };
    }
}
