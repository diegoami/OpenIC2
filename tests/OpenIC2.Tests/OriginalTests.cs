using System.Buffers.Binary;
using System.Text;
using OpenIC2.Original;
using Xunit;

namespace OpenIC2.Tests;

/// <summary>Reading windows and pictures out of a program, on an invented one.</summary>
public class OriginalTests
{
    private static byte[] Text(string s) => [(byte)s.Length, .. Encoding.Latin1.GetBytes(s)];
    private static byte[] Int(int n) { var b = new byte[4]; BinaryPrimitives.WriteInt32LittleEndian(b, n); return b; }
    private static byte[] Bytes(byte[] data) => [10, .. Int(data.Length), .. data];

    /// <summary>A bitmap 4 points wide with 1 bit for each, rows from the bottom.</summary>
    private static byte[] Bitmap(int zero, int one, params byte[] rows) =>
    [
        .. "BM"u8, .. Int(62 + rows.Length * 4), .. Int(0), .. Int(62), .. Int(40), .. Int(4), .. Int(rows.Length), 1, 0, 1, 0, .. Int(0),
        .. Int(0), .. Int(0), .. Int(0), .. Int(0), .. Int(0), .. Int(zero), .. Int(one), .. rows.SelectMany(r => new byte[] { r, 0, 0, 0 }),
    ];

    private static byte[] Window()
    {
        byte[] picture = Bitmap(0x112233, 0x445566, 0b0011_0000, 0b0101_0000), mask = Bitmap(0, 0xFFFFFF, 0, 0b1000_0000);
        return
        [
            .. "TPF0"u8, .. Text("TShip"), .. Text("Ship"),
            .. Text("Width"), 3, 0x2C, 1, .. Text("Top"), 2, 0xFE, .. Text("Caption"), 6, .. Text("A ship"), .. Text("Visible"), 9,
            .. Text("Icons"), 11, .. Text("a"), .. Text("b"), 0, .. Text("List"), 1, 2, 5, 8, 0, 0,
            .. Text("TImageList"), .. Text("Sails"), .. Text("Width"), 2, 2, .. Text("Height"), 2, 2,
            .. Text("Bitmap"), .. Bytes([.. Int(picture.Length), .. Int(2), .. picture, .. mask]), 0, 0,
            .. Text("TButton"), .. Text("Go"), .. Text("Glyph.Data"), .. Bytes([.. Int(picture.Length), .. picture]), 0, 0,
            0,
        ];
    }

    private static byte[] Program(byte[] window)
    {
        var file = new byte[0x300 + window.Length];
        void Put(int at, params byte[] bytes) => bytes.CopyTo(file, at);
        Put(0, "MZ"u8.ToArray());
        Put(0x3C, Int(0x40));
        Put(0x40, "PE"u8.ToArray());
        Put(0x46, 1);                                   // one section
        Put(0x54, 0xE0);                                // length of the second header
        Put(0x58, 0x0B, 1);
        Put(0x58 + 96 + 16, Int(0x1000));
        int section = 0x58 + 0xE0;
        Put(section + 12, Int(0x1000));
        Put(section + 16, Int(0x100 + window.Length));
        Put(section + 20, Int(0x200));
        Put(0x200 + 14, 1);                             // kinds
        Put(0x210, [.. Int(10), .. Int(int.MinValue | 0x20)]);
        Put(0x220 + 12, 1);                             // names
        Put(0x230, [.. Int(int.MinValue | 0x60), .. Int(int.MinValue | 0x40)]);
        Put(0x240 + 14, 1);                             // languages
        Put(0x250, [.. Int(1033), .. Int(0x80)]);
        Put(0x260, [5, 0, .. Encoding.Unicode.GetBytes("TSHIP")]);
        Put(0x280, [.. Int(0x1100), .. Int(window.Length)]);
        Put(0x300, window);
        return file;
    }

    [Fact]
    public void AWindowIsReadFromTheProgram()
    {
        var program = new ProgramResources(Program(Window()));
        Assert.Equal(["TSHIP"], program.FormNames);
        FormObject ship = program.Form("TShip");
        Assert.Equal((300, -2, "A ship", true), (ship.Number("Width"), ship.Number("Top"), ship.Text("Caption"), ship.Flag("Visible", false)));
        Assert.Equal(["a", "b"], (string[])ship.Properties["Icons"]!);
        Assert.Equal([5, false], (object?[])ship.Properties["List"]!);
        Assert.Equal(["Ship", "Sails", "Go"], ship.All().Select(p => p.Name));
        Assert.Throws<InvalidDataException>(() => program.Form("TBoat"));
    }

    [Fact]
    public void PicturesKeepTheirColoursAndHoles()
    {
        FormObject ship = FormReader.Read(Window());
        const uint a = 0xFF112233, b = 0xFF445566;
        Picture[] sails = Picture.FromImageList(ship.Part("Sails"));
        Assert.Equal(2, sails.Length);
        Assert.Equal([0, b, a, a], sails[0].Points);
        Assert.Equal([a, b, b, b], sails[1].Points);
        Assert.Equal([0, b, 0, b, 0, 0, b, b], Picture.FromGlyph(ship.Part("Go")).Points);
    }

    [Fact]
    public void DamagedFilesAreRefused()
    {
        Assert.Throws<InvalidDataException>(() => new HelpFile([]));
        Assert.Throws<InvalidDataException>(() => new HelpFile([0x3F, 0x5F, 3, 0, 100, 0, 0, 0]));
        byte[] window = Window(), program = Program(window);
        for (int length = 0; length < window.Length; length++)
            Assert.Throws<InvalidDataException>(() => FormReader.Read(window[..length]));
        for (int length = 0; length < program.Length; length++)
            Assert.Throws<InvalidDataException>(() => new ProgramResources(program[..length]));
    }
}
