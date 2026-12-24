using System.Buffers.Binary;
using System.Text;

namespace OpenIC2.Original;

/// <summary>A window or a part of one, as designed in Delphi: its class, name, properties and parts.</summary>
public sealed record FormObject(string Class, string Name, IReadOnlyDictionary<string, object?> Properties, IReadOnlyList<FormObject> Parts)
{
    public int Number(string property, int otherwise = 0) => Properties.GetValueOrDefault(property) is int n ? n : otherwise;
    public string Text(string property, string otherwise = "") => Properties.GetValueOrDefault(property) is string s ? s : otherwise;
    public bool Flag(string property, bool otherwise) => Properties.GetValueOrDefault(property) is bool b ? b : otherwise;

    /// <summary>This object and everything in it, in the order of the design.</summary>
    public IEnumerable<FormObject> All() => Parts.SelectMany(p => p.All()).Prepend(this);

    public FormObject Part(string name) => All().FirstOrDefault(p => p.Name == name)
        ?? throw new InvalidDataException($"The window {Name} has no part {name}.");
}

/// <summary>
/// Reads Delphi's binary form format, "TPF0". Numbers become int, names of constants strings, sets arrays of strings,
/// lists arrays of objects and pictures arrays of bytes.
/// </summary>
public static class FormReader
{
    public static bool IsForm(ReadOnlySpan<byte> data) => data.StartsWith("TPF0"u8);

    /// <exception cref="InvalidDataException">The data are damaged, or use a kind of value that is not known here.</exception>
    public static FormObject Read(byte[] data)
    {
        if (!IsForm(data)) throw new InvalidDataException("This is not a Delphi window.");
        try
        {
            return new Reader(data).Object(0);
        }
        catch (ArgumentOutOfRangeException e)
        {
            throw new InvalidDataException("The window's design is cut short.", e);
        }
    }

    private sealed class Reader(byte[] data)
    {
        private const int Deepest = 50;
        private int at = 4;

        private ReadOnlySpan<byte> Take(int length)
        {
            var bytes = data.AsSpan(at, length);
            at += length;
            return bytes;
        }

        private byte Byte() => Take(1)[0];
        private string Name() => Encoding.Latin1.GetString(Take(Byte()));
        private bool Ends()
        {
            if (data.AsSpan(at, 1)[0] != 0) return false;
            at++;
            return true;
        }

        public FormObject Object(int depth)
        {
            if (depth > Deepest) throw new InvalidDataException("The window's parts are nested too deeply.");
            if ((data.AsSpan(at, 1)[0] & 0xF0) == 0xF0 && (Byte() & 2) != 0) Value(0);     // place among its neighbours
            string type = Name(), name = Name();
            var properties = new Dictionary<string, object?>();
            while (!Ends())
            {
                string property = Name();
                properties[property] = Value(0);
            }
            var parts = new List<FormObject>();
            while (!Ends()) parts.Add(Object(depth + 1));
            return new FormObject(type, name, properties, parts);
        }

        private object? Value(int depth)
        {
            if (depth > Deepest) throw new InvalidDataException("The window's values are nested too deeply.");
            byte kind = Byte();
            switch (kind)
            {
                case 0 or 13: return null;
                case 1:
                    var list = new List<object?>();
                    while (!Ends()) list.Add(Value(depth + 1));
                    return list.ToArray();
                case 2: return (int)(sbyte)Byte();
                case 3: return (int)BinaryPrimitives.ReadInt16LittleEndian(Take(2));
                case 4: return BinaryPrimitives.ReadInt32LittleEndian(Take(4));
                case 6 or 7: return Name();
                case 8: return false;
                case 9: return true;
                case 10: return Take(BinaryPrimitives.ReadInt32LittleEndian(Take(4))).ToArray();
                case 11:
                    var set = new List<string>();
                    while (!Ends()) set.Add(Name());
                    return set.ToArray();
                default: throw new InvalidDataException($"The window has a value of the unknown kind {kind}.");
            }
        }
    }
}
