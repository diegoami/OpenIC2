using System.Diagnostics;
using System.Runtime.InteropServices;

namespace OpenIC2.App;

/// <summary>Plays the original's sounds with what the system offers. Without a player there is silence, never an error.</summary>
public static partial class Sounds
{
    private const uint Async = 1, FromFile = 0x20000, NoDefault = 2;
    private static string? player;
    private static Process? playing;

    [LibraryImport("winmm.dll", EntryPoint = "PlaySoundW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PlaySound(string file, nint module, uint flags);

    public static void Play(string? file)
    {
        if (file is null) return;
        if (OperatingSystem.IsWindows())
        {
            PlaySound(file, 0, Async | FromFile | NoDefault);
            return;
        }
        player ??= (OperatingSystem.IsMacOS() ? (string[])["afplay"] : ["paplay", "pw-play", "aplay"]).Select(Find).FirstOrDefault(p => p is not null) ?? "";
        if (player == "") return;
        try
        {
            var start = new ProcessStartInfo(player) { RedirectStandardError = true, RedirectStandardOutput = true };
            start.ArgumentList.Add(file);
            // One at a time, or fast battles would start dozens of players.
            if (playing is { HasExited: false }) return;
            playing?.Dispose();
            playing = Process.Start(start);
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException)
        {
            player = "";
        }
    }

    private static string? Find(string name) => (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)
        .Select(folder => Path.Combine(folder, name)).FirstOrDefault(File.Exists);
}
