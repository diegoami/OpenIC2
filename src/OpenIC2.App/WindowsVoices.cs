using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace OpenIC2.App;

/// <summary>
/// Plays short sounds over each other through Windows' wave output. Every sound keeps a few outputs open, so that it starts at once. Only for the
/// window's thread.
/// </summary>
internal static unsafe partial class WindowsVoices
{
    private const int VoicesPerSound = 4;
    private const uint Mapper = uint.MaxValue, InQueue = 0x10;

    [StructLayout(LayoutKind.Sequential)]
    private struct Header
    {
        public nint Data;
        public uint Length, Recorded;
        public nuint User;
        public uint Flags, Loops;
        public nint Next;
        public nuint Reserved;
    }

    /// <summary>Format and samples of a file, in memory that stays where it is.</summary>
    private sealed record Sound(nint Format, nint Data, uint Length)
    {
        public List<(nint Output, nint Header)> Voices { get; } = [];
    }

    private static readonly Dictionary<string, Sound?> sounds = [];

    [LibraryImport("winmm.dll")]
    private static partial uint waveOutOpen(out nint output, uint device, nint format, nint callback, nint instance, uint flags);
    [LibraryImport("winmm.dll")]
    private static partial uint waveOutPrepareHeader(nint output, nint header, uint size);
    [LibraryImport("winmm.dll")]
    private static partial uint waveOutUnprepareHeader(nint output, nint header, uint size);
    [LibraryImport("winmm.dll")]
    private static partial uint waveOutWrite(nint output, nint header, uint size);
    [LibraryImport("winmm.dll")]
    private static partial uint waveOutReset(nint output);
    [LibraryImport("winmm.dll")]
    private static partial uint waveOutClose(nint output);

    /// <summary>Starts a sound and returns at once. False if this way does not work here.</summary>
    public static bool Play(string file)
    {
        if (!sounds.TryGetValue(file, out Sound? sound)) sounds[file] = sound = Read(file);
        if (sound is null) return false;
        for (int i = 0; i < sound.Voices.Count; i++)
        {
            (nint output, nint header) = sound.Voices[i];
            if ((Volatile.Read(ref ((Header*)header)->Flags) & InQueue) != 0) continue;      // still playing
            if (waveOutWrite(output, header, (uint)sizeof(Header)) == 0) return true;
            Close(output, header);                                                          // the loudspeaker is gone, perhaps there is another
            sound.Voices.RemoveAt(i--);
        }
        if (sound.Voices.Count == VoicesPerSound) return true;                              // enough of it at once
        if (waveOutOpen(out nint fresh, Mapper, sound.Format, 0, 0, 0) != 0) return false;
        nint block = (nint)NativeMemory.AllocZeroed((nuint)sizeof(Header));
        (((Header*)block)->Data, ((Header*)block)->Length) = (sound.Data, sound.Length);
        if (waveOutPrepareHeader(fresh, block, (uint)sizeof(Header)) != 0 || waveOutWrite(fresh, block, (uint)sizeof(Header)) != 0)
        {
            Close(fresh, block);
            return false;
        }
        sound.Voices.Add((fresh, block));
        return true;
    }

    private static void Close(nint output, nint header)
    {
        waveOutReset(output);
        waveOutUnprepareHeader(output, header, (uint)sizeof(Header));
        // Memory that the system may still hold is not given back.
        if (waveOutClose(output) == 0) NativeMemory.Free((void*)header);
    }

    private static Sound? Read(string file)
    {
        try
        {
            return Find(File.ReadAllBytes(file)) is var (format, data) ? new Sound(Keep(format, 18), Keep(data, 0), (uint)data.Length) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The format and the samples in a WAV file, or null if it has none.</summary>
    internal static (byte[] Format, byte[] Data)? Find(byte[] wav)
    {
        byte[]? format = null;
        for (long at = 12; at + 8 <= wav.Length;)
        {
            uint name = BinaryPrimitives.ReadUInt32LittleEndian(wav.AsSpan((int)at)), size = BinaryPrimitives.ReadUInt32LittleEndian(wav.AsSpan((int)at + 4));
            int start = (int)at + 8, length = (int)Math.Min(size, wav.Length - start);
            if (name == 0x20746D66 && length >= 16) format = wav.AsSpan(start, length).ToArray();
            else if (name == 0x61746164 && length > 0 && format is not null) return (format, wav.AsSpan(start, length).ToArray());
            at += 8 + (long)size + (size & 1);
        }
        return null;
    }

    private static nint Keep(byte[] bytes, int atLeast)
    {
        nint memory = (nint)NativeMemory.AllocZeroed((nuint)Math.Max(bytes.Length, atLeast));
        Marshal.Copy(bytes, 0, memory, bytes.Length);
        return memory;
    }
}
