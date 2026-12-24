using System.Buffers.Binary;
using System.Text;

namespace OpenIC2.Original;

/// <summary>The resources of a 32-bit Windows program. It is only read, never run.</summary>
public sealed class ProgramResources
{
    private const int RawData = 10;
    private readonly Dictionary<string, byte[]> named = [];

    /// <exception cref="InvalidDataException">The file is no 32-bit Windows program, or it is damaged.</exception>
    public ProgramResources(byte[] program)
    {
        try
        {
            Read(program);
        }
        catch (Exception e) when (e is ArgumentOutOfRangeException or OverflowException)
        {
            throw new InvalidDataException("The program file is damaged.", e);
        }
    }

    /// <summary>Names of the windows, in capitals, as in "TUNITMAP".</summary>
    public IEnumerable<string> FormNames => named.Where(r => FormReader.IsForm(r.Value)).Select(r => r.Key);

    /// <summary>Reads the design of a window.</summary>
    public FormObject Form(string name) => named.TryGetValue(name.ToUpperInvariant(), out byte[]? data)
        ? FormReader.Read(data)
        : throw new InvalidDataException($"The program has no window {name}.");

    private void Read(byte[] file)
    {
        if (file.Length < 0x40 || U16(file, 0) != 0x5A4D) throw new InvalidDataException("This is not a Windows program.");
        int header = I32(file, 0x3C);
        if (I32(file, header) != 0x4550 || U16(file, header + 24) != 0x10B) throw new InvalidDataException("This is not a 32-bit Windows program.");
        int sections = header + 24 + U16(file, header + 20);
        int resources = I32(file, header + 24 + 96 + 16);
        int Offset(int address)
        {
            for (int s = 0; s < U16(file, header + 6); s++)
            {
                int section = sections + s * 40, start = I32(file, section + 12);
                if (address >= start && address - start < I32(file, section + 16)) return address - start + I32(file, section + 20);
            }
            throw new InvalidDataException("The program's resources are missing.");
        }

        int root = Offset(resources);
        foreach (var (type, _, names) in Entries(file, root, root))
        {
            if (type != RawData) continue;
            foreach (var (_, name, languages) in Entries(file, root, names & int.MaxValue))
            {
                if (name is null) continue;
                foreach (var (_, _, entry) in Entries(file, root, languages & int.MaxValue).Take(1))
                    named[name] = file.AsSpan(Offset(I32(file, root + entry)), I32(file, root + entry + 4)).ToArray();
            }
        }
    }

    /// <summary>One directory. Offsets are from the start of the resources; the root itself is given as such.</summary>
    private static IEnumerable<(int Id, string? Name, int Offset)> Entries(byte[] file, int root, int directory)
    {
        if (directory != root) directory += root;
        int count = U16(file, directory + 12) + U16(file, directory + 14);
        for (int i = 0; i < count; i++)
        {
            int id = I32(file, directory + 16 + i * 8), offset = I32(file, directory + 20 + i * 8);
            string? name = null;
            if (id < 0)
            {
                int at = root + (id & int.MaxValue);
                name = Encoding.Unicode.GetString(file.AsSpan(at + 2, U16(file, at) * 2));
            }
            yield return (id, name, offset);
        }
    }

    private static int I32(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));
    private static int U16(byte[] b, int at) => BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(at));
}
