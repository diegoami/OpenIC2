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

    /// <summary>Waits for Windows to finish playing the file, as the original does at 0x45BF28.</summary>
    internal static bool PlayWindowsToEnd(string file) => PlaySound(file, 0, FromFile | NoDefault);

    public static void Play(string? file)
    {
        if (file is null) return;
        if (OperatingSystem.IsWindows())
        {
            // Windows' simple call ends the sound before it, and a step of 0.02 seconds is then over before it is heard. So sounds may overlap.
            if (!WindowsVoices.Play(file)) PlaySound(file, 0, Async | FromFile | NoDefault);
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

    private static readonly Dictionary<string, TimeSpan> lengths = [];

    /// <summary>How long a WAV file plays. Nothing for one that is missing or cannot be read.</summary>
    public static TimeSpan Length(string? file)
    {
        if (file is null) return TimeSpan.Zero;
        if (lengths.TryGetValue(file, out TimeSpan known)) return known;
        try
        {
            using var reader = new BinaryReader(File.OpenRead(file));
            reader.BaseStream.Position = 12;        // "RIFF", size, "WAVE"
            uint bytesPerSecond = 0;
            while (true)
            {
                uint name = reader.ReadUInt32(), size = reader.ReadUInt32();
                long next = reader.BaseStream.Position + size + (size & 1);
                if (name == 0x20746D66)             // "fmt "
                {
                    reader.BaseStream.Position += 8;
                    bytesPerSecond = reader.ReadUInt32();
                }
                else if (name == 0x61746164)        // "data"
                    return lengths[file] = bytesPerSecond == 0 ? TimeSpan.Zero : TimeSpan.FromSeconds(Math.Min((double)size / bytesPerSecond, 5));
                reader.BaseStream.Position = next;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return lengths[file] = TimeSpan.Zero;
        }
    }

    private static string? Find(string name) => (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)
        .Select(folder => Path.Combine(folder, name)).FirstOrDefault(File.Exists);
}
