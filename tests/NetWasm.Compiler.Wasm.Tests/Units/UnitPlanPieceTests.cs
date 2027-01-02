// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

// A large program's plans write each name once and are held in pieces, of which none grows with the program.
public sealed class UnitPlanPieceTests
{
    private const string Name = "Some.Namespace.Generic`1[[Some.Namespace.Argument]].Method(System.Int32)";

    [Fact]
    public void AStringIsWrittenOnce()
    {
        var writer = new UnitModelWriter(new UnitNumberedStringWriter(), UnitGrowingRoom.Instance, 16);
        string?[] strings = [Name, null, "", "n\u00e9e", "\u540d", "\ud800", Name, "\u540d", ""];
        foreach (var value in strings[..6]) writer.String(value);
        var distinct = writer.Length;
        foreach (var value in strings[6..]) writer.String(value);

        // A length, a width and a byte a character, or two where a character needs them; then a number.
        Assert.Equal((4 + 1 + Name.Length) + 4 + (4 + 1) + (4 + 1 + 3) + (4 + 1 + 2) + (4 + 1 + 2), distinct);
        Assert.Equal(distinct + 3 * 4, writer.Length);
        var reader = new UnitModelReader(writer.ToArray(), UnitWholeByteSource.Instance, new UnitNumberedStringReader(), null!, null!);
        var read = strings.Select(_ => reader.String()).ToArray();
        Assert.Equal(strings, read);
        Assert.Same(read[0], read[6]);
        Assert.True(reader.AtEnd);
    }

    [Fact]
    public void AStringNoneWroteIsRefused()
    {
        var writer = new UnitModelWriter();
        writer.Int(UnitNumberedStringWriter.FirstNumber);

        Assert.Throws<InvalidDataException>(() =>
            new UnitModelReader(writer.ToArray(), UnitWholeByteSource.Instance, new UnitNumberedStringReader(), null!, null!).String());
    }

    // The writer's buffer holds 16 bytes, so values fall on both sides of every end, and one is longer than it.
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(16)]
    [InlineData(1000)]
    public void WhatIsWrittenInPiecesReadsBackFromAnyPieces(int length)
    {
        var room = new UnitPlanRoom(new Limit(long.MaxValue));
        var writer = new UnitModelWriter(new UnitNumberedStringWriter(), room, 16);
        var type = CliTypeIdentity.Named(new AssemblyIdentity("App"), "Shapes", "Point", isValueType: true);
        for (var index = 0; index < 20; index++)
        {
            writer.Int(index);
            writer.Bool(index % 2 == 0);
            writer.String(Name + index);
            writer.Type(type);
            writer.Bytes([1, 2, 3]);
            writer.Long(long.MaxValue - index);
        }
        writer.Finish();
        writer.Finish();
        Assert.True(room.Pieces.Count > 20);
        Assert.All(room.Pieces, static piece => Assert.False(piece.IsEmpty));

        var bytes = room.Pieces.SelectMany(static piece => piece.ToArray()).ToArray();
        ImmutableArray<ReadOnlyMemory<byte>> pieces = [.. bytes.Chunk(length).Select(static piece => (ReadOnlyMemory<byte>)piece), default];
        var reader = new UnitModelReader(default, new UnitPieceByteSource(pieces), new UnitNumberedStringReader(), null!, null!);
        for (var index = 0; index < 20; index++)
        {
            Assert.False(reader.AtEnd);
            Assert.Equal(index, reader.Int());
            Assert.Equal(index % 2 == 0, reader.Bool());
            Assert.Equal(Name + index, reader.String());
            Assert.Equal(type, reader.Type());
            Assert.Equal([1, 2, 3], reader.Section().ToArray());
            Assert.Equal(long.MaxValue - index, reader.Long());
        }
        Assert.True(reader.AtEnd);
        Assert.Throws<InvalidDataException>(() => reader.Int());
    }

    [Fact]
    public void PlansPastThePolicysSizeAreRefused()
    {
        var writer = new UnitModelWriter(new UnitNumberedStringWriter(), new UnitPlanRoom(new Limit(1000)), 16);

        for (var index = 0; index < 250; index++) writer.Int(index);
        writer.Finish();
        writer.Int(1);
        var thrown = Assert.Throws<UnitPlansTooLargeException>(writer.Finish);

        Assert.Equal("its plans take 1,004 bytes or more, too much of the memory the compiler may use", thrown.Message);
    }

    [Fact]
    public void ACompileKeepsPlansThatFitInMemory()
    {
        var policy = new UnitPlanMemoryPolicy();

        Assert.True(policy.Allows(1 << 20));
        Assert.False(policy.Allows(long.MaxValue));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(9)]
    public void AFileIsReadInPieces(int length)
    {
        var path = Path.Combine(Path.GetTempPath(), "netwasm-pieces-" + Guid.NewGuid().ToString("N"));
        var bytes = Enumerable.Range(1, length).Select(static value => (byte)value).ToArray();
        var compile = Guid.NewGuid();
        File.WriteAllBytes(path, [.. bytes, .. compile.ToByteArray()]);
        try
        {
            var pieces = new UnitFilePieceReader(4).Read(path);

            Assert.Equal(compile, pieces.Compile);
            Assert.Equal(bytes.Chunk(4), pieces.Pieces.Select(static piece => piece.ToArray()));
            Assert.Equal(bytes, new UnitFilePieceReader(UnitPlanRoom.PieceLength).Read(path).Pieces.SelectMany(static piece => piece.ToArray()));
            File.WriteAllBytes(path, new byte[UnitCompileStamp.Size - 1]);
            Assert.Throws<EndOfStreamException>(() => new UnitFilePieceReader(4).Read(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void NeedsItsCollaboratorsAndInputs()
    {
        var writer = new UnitModelWriter();
        var reader = new UnitModelReader(default, null!, null!);

        Assert.Throws<ArgumentNullException>("strings", () => new UnitModelWriter(null!, UnitGrowingRoom.Instance, 1));
        Assert.Throws<ArgumentNullException>("room", () => new UnitModelWriter(UnitWholeStringWriter.Instance, null!, 1));
        Assert.Throws<ArgumentNullException>("sizes", () => new UnitPlanRoom(null!));
        Assert.Throws<ArgumentNullException>("written", () => new UnitPlanRoom(new Limit(1)).Make(null!));
        foreach (var strings in new IUnitStringWriter[] { new UnitNumberedStringWriter(), UnitWholeStringWriter.Instance })
        {
            Assert.Throws<ArgumentNullException>("writer", () => strings.Write(null!, ""));
            Assert.Throws<ArgumentNullException>("value", () => strings.Write(writer, null!));
        }
        Assert.Throws<ArgumentNullException>("reader", () => new UnitNumberedStringReader().Read(null!));
        Assert.Throws<ArgumentNullException>("reader", () => UnitWholeStringReader.Instance.Read(null!));
        Assert.Throws<ArgumentNullException>("path", () => new UnitFilePieceReader(UnitPlanRoom.PieceLength).Read(null!));
        Assert.Throws<ArgumentNullException>("pieces", () => new FileUnitKeptCompileLoader(null!, new UnitStampedFileReader()));
        Assert.Throws<ArgumentNullException>("files", () => new FileUnitKeptCompileLoader(new UnitFilePieceReader(4), null!));
        Assert.Throws<ArgumentNullException>("path", () => new UnitStampedFileReader().Read(null!));
        Assert.True(reader.AtEnd);
    }

    private sealed class Limit(long bytes) : IUnitPlanSizePolicy
    {
        public bool Allows(long length) => length <= bytes;
    }
}
