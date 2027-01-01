using System.Buffers.Binary;

namespace OpenIC2.Engine;

/// <summary>
/// The game's global state, laid out exactly as in the original program's memory.
/// Every address in the engine is an original address, so a state can be compared with the
/// original byte for byte, leftover bytes included. Tidier views can be built on top later.
/// </summary>
public sealed class GameMemory
{
    /// <summary>First address held: the start of the original's uninitialised data.</summary>
    public const int Start = 0x45E000;

    /// <summary>End (exclusive). From here on the original keeps window objects, not game state.</summary>
    public const int End = 0x4A0BD0;

    private readonly byte[] bytes = new byte[End - Start];

    public Span<byte> Image => bytes;

    /// <summary>The optional scenario rule, stored separately from the original's memory image.</summary>
    public PairScenario? JointAlliance { get; set; }


    /// <summary>A view of the state at an original address. Throws if any of it is outside the image.</summary>
    public Span<byte> At(int address, int length) => bytes.AsSpan(address - Start, length);

    public byte U8(int address) => bytes[address - Start];

    public short I16(int address) => BinaryPrimitives.ReadInt16LittleEndian(At(address, 2));

    public ushort U16(int address) => BinaryPrimitives.ReadUInt16LittleEndian(At(address, 2));

    public int I32(int address) => (int)U32(address);

    public uint U32(int address) => BinaryPrimitives.ReadUInt32LittleEndian(At(address, 4));

    public void SetU8(int address, byte value) => bytes[address - Start] = value;

    /// <summary>Stores the low 16 bits, as the original's word stores do.</summary>
    public void SetI16(int address, int value) => BinaryPrimitives.WriteInt16LittleEndian(At(address, 2), (short)value);

    public void SetU32(int address, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(At(address, 4), value);

    public void SetI32(int address, int value) => SetU32(address, (uint)value);

    /// <summary>Copies bytes; the ranges may overlap.</summary>
    public void Copy(int from, int to, int length) => At(from, length).CopyTo(At(to, length));
}
