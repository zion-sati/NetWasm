// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers.Binary;
using System.Runtime.InteropServices.Sidecars;
using System.Text;

namespace NetWasm.Compiler.Tests.Symbols;

// The source of CoreLib's reader of a program's symbols files, compiled into this assembly. It reads the entries without
// checking each read, so whatever a file holds, it is refused or every string lies inside it.
public sealed class SymbolSidecarParserTests
{
    private const int HeaderSize = 80;
    private const string BuildId = "0123456789abcdef0123456789abcdef";
    private const string Text = "Shop.OrderCart";

    // Shop.Order, whose names lie inside its full name, and Cart, which has no namespace.
    private static readonly int[] TypeFields =
    [
        3, 5, 5, 0, 4, 0, 10, 0, 10,
        4, 0, 4, 0, -1, 0, 4, 0, 4,
    ];

    private static readonly int[] MethodFields = [3, 0, 10, 4, 10, 4];

    private static readonly int[] Extremes =
        [int.MinValue, int.MinValue + 1, -15, -10, -2, -1, 0, 1, 4, 5, 10, 14, 15, 1 << 30, int.MaxValue - 1, int.MaxValue];

    [Fact]
    public void TypesReadBackFromTheirStepsAndOwnTexts()
    {
        var sidecar = Parse(TypeFile());

        Assert.Equal(2, sidecar.Count);
        Assert.Equal((3, "Order", "Shop", "Shop.Order", "Shop.Order"), Entry(sidecar, 0));
        Assert.Equal((7, "Cart", null, "Cart", "Cart"), Entry(sidecar, 1));
    }

    [Fact]
    public void MethodsKeepTheirIdsAndPlaces()
    {
        var sidecar = Parse(File(1, SymbolSidecar.MethodKind, 2, 1, MethodFields), SymbolSidecar.MethodKind);

        Assert.Equal((3, "Shop.Order"), (sidecar.Id(0), sidecar.String(0, 0)));
        Assert.Equal((4, "Cart"), (sidecar.Id(1), sidecar.String(1, 0)));
    }

    [Fact]
    public void AFileWithoutEntriesHasNone() =>
        Assert.Equal(0, Parse(File(2, SymbolSidecar.TypeKind, 0, 4, [], string.Empty)).Count);

    [Fact]
    public void AFileCutShortAnywhereIsRefused()
    {
        var file = TypeFile();
        for (var length = 0; length < file.Length; length++)
        {
            var cut = file[..length];
            Assert.Throws<FormatException>(() => Parse(cut));
        }
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(4, 1)]
    [InlineData(4, 3)]
    [InlineData(6, 2)]
    [InlineData(8, 102)]
    [InlineData(70, 97)]
    [InlineData(72, -1)]
    [InlineData(72, 3)]
    [InlineData(72, int.MinValue)]
    [InlineData(72, int.MaxValue)]
    [InlineData(76, 1)]
    [InlineData(76, -4)]
    [InlineData(76, int.MaxValue)]
    public void AnotherHeaderIsRefused(int offset, int value)
    {
        var file = TypeFile();
        if (offset is 0 or 72 or 76)
            BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(offset), value);
        else
            BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(offset), (ushort)value);

        Assert.Throws<FormatException>(() => Parse(file));
    }

    [Fact]
    public void AMethodFileOfTheTypesVersionIsRefused() =>
        Assert.Throws<FormatException>(() =>
            Parse(File(2, SymbolSidecar.MethodKind, 2, 1, MethodFields), SymbolSidecar.MethodKind));

    [Theory]
    [InlineData("")]
    [InlineData("0123456789abcdef0123456789abcde")]
    [InlineData("0123456789abcdef0123456789abcdeF")]
    public void AnotherBuildsFileIsRefused(string buildId) =>
        Assert.Throws<FormatException>(() => new SymbolSidecarParser().Parse(TypeFile(), SymbolSidecar.TypeKind, buildId));

    [Theory]
    // The first ID below zero, a second one that repeats or goes back, and sums past the largest number.
    [InlineData(0, -1)]
    [InlineData(0, int.MaxValue)]
    [InlineData(9, 0)]
    [InlineData(9, -1)]
    [InlineData(9, int.MaxValue)]
    // A place before the text, past its end and past the largest number.
    [InlineData(1, -1)]
    [InlineData(1, 10)]
    [InlineData(10, 1)]
    [InlineData(10, int.MaxValue)]
    // A length past the end, and one below that of no string.
    [InlineData(2, 10)]
    [InlineData(2, int.MaxValue)]
    [InlineData(17, 5)]
    [InlineData(2, -2)]
    [InlineData(13, int.MinValue)]
    public void AnEntryOutsideTheFileIsRefused(int field, int value) =>
        Assert.Throws<FormatException>(() => Parse(TypeFile(field, value)));

    // Every pair of fields with every pair of extreme values: sums that go past the largest number come out anywhere.
    [Fact]
    public void WhateverItsEntriesHoldAFileIsRefusedOrReadInside()
    {
        var read = 0;
        for (var first = 0; first < TypeFields.Length; first++)
            for (var second = first; second < TypeFields.Length; second++)
                foreach (var one in Extremes)
                    foreach (var other in Extremes)
                    {
                        var file = TypeFile(first, one, second, other);
                        SymbolSidecar sidecar;
                        try
                        {
                            sidecar = Parse(file);
                        }
                        catch (FormatException)
                        {
                            continue;
                        }
                        read++;
                        for (var entry = 0; entry < sidecar.Count; entry++)
                            for (var index = 0; index < sidecar.StringsPerEntry; index++)
                                Assert.Contains(sidecar.String(entry, index) ?? string.Empty, Text, StringComparison.Ordinal);
                    }
        Assert.NotEqual(0, read);
    }

    [Fact]
    public void RejectsWhatIsMissing()
    {
        var parser = new SymbolSidecarParser();
        Assert.Throws<ArgumentNullException>(() => parser.Parse(null!, SymbolSidecar.TypeKind, BuildId));
        Assert.Throws<ArgumentNullException>(() => parser.Parse(TypeFile(), SymbolSidecar.TypeKind, null!));
    }

    private static (int, string?, string?, string?, string?) Entry(SymbolSidecar sidecar, int entry) =>
        (sidecar.Id(entry), sidecar.String(entry, 0), sidecar.String(entry, 1), sidecar.String(entry, 2),
            sidecar.String(entry, 3));

    private static SymbolSidecar Parse(byte[] file, ushort kind = SymbolSidecar.TypeKind) =>
        new SymbolSidecarParser().Parse(file, kind, BuildId);

    private static byte[] TypeFile() => File(2, SymbolSidecar.TypeKind, 2, 4, TypeFields);

    private static byte[] TypeFile(int field, int value) => TypeFile(field, value, field, value);

    private static byte[] TypeFile(int first, int one, int second, int other)
    {
        var file = TypeFile();
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(HeaderSize + first * sizeof(int)), one);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(HeaderSize + second * sizeof(int)), other);
        return file;
    }

    private static byte[] File(ushort version, ushort kind, int count, int stringsPerEntry, int[] fields, string text = Text)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(SymbolSidecar.Magic);
        writer.Write(version);
        writer.Write(kind);
        writer.Write(Encoding.Unicode.GetBytes(BuildId));
        writer.Write(count);
        writer.Write(stringsPerEntry);
        foreach (var field in fields)
            writer.Write(field);
        writer.Write(Encoding.Unicode.GetBytes(text));
        return stream.ToArray();
    }
}
