// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers;
using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Metadata.Tests.Inputs;

public sealed class IlContentWriterTests
{
    // The IL scan steps over each instruction by its operand size: the specification's for
    // every opcode ECMA-335 defines, and none (the scan stops) for any other byte.
    [Fact]
    public void EveryOpcodesOperandSizeIsTheSpecifications()
    {
        var defined = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(field => (OpCode)field.GetValue(null)!)
            .Where(opcode => opcode.OpCodeType != OpCodeType.Nternal)
            .ToArray();
        for (var value = 0; value <= 0xFF; value++)
        {
            // switch and the two-byte prefix are read before the table.
            if (value is 0x45 or 0xFE) continue;
            var opcode = defined.SingleOrDefault(candidate => candidate.Size == 1 && (byte)candidate.Value == value);
            Assert.True(Size(opcode) == IlContentWriter.OneByteOperandSize((byte)value), $"0x{value:x2}");
        }
        for (var value = 0; value <= 0xFF; value++)
        {
            var opcode = defined.SingleOrDefault(candidate => candidate.Size == 2 && (byte)candidate.Value == value);
            // no. (0xFE 0x19) is ECMA-335's, though Reflection.Emit has no field for it.
            var expected = value == 0x19 ? 1 : Size(opcode);
            Assert.True(expected == IlContentWriter.TwoByteOperandSize((byte)value), $"0xfe 0x{value:x2}");
        }
    }

    private static int Size(OpCode opcode) => opcode.Size == 0 ? -1 : opcode.OperandType switch
    {
        OperandType.InlineNone => 0,
        OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
        OperandType.InlineVar => 2,
        OperandType.InlineI8 or OperandType.InlineR => 8,
        _ => 4,
    };

    // A string literal is hashed by its text, so a literal another body's edit moves in the
    // heap is unchanged; after an opcode the scan does not know, bytes are taken as they are.
    [Theory]
    [InlineData(new byte[] { 0x24, 0x01 }, new byte[] { 0x24, 0x02 })]
    [InlineData(new byte[] { 0xFE, 0x08, 0x01 }, new byte[] { 0xFE, 0x08, 0x02 })]
    [InlineData(new byte[] { 0x00, 0xFE }, new byte[] { 0x00, 0xFF })]
    [InlineData(new byte[] { 0x45, 0x01, 0x00 }, new byte[] { 0x45, 0x01, 0x01 })]
    [InlineData(new byte[] { 0x45, 0xFF, 0xFF, 0xFF, 0xFF, 0x2A }, new byte[] { 0x45, 0xFF, 0xFF, 0xFF, 0xFF, 0x00 })]
    [InlineData(new byte[] { 0x45, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x2A },
        new byte[] { 0x45, 0x01, 0x00, 0x00, 0x00, 0x04, 0x00, 0x00, 0x00, 0x2A })]
    public void IlAfterAnOpcodeTheScanDoesNotKnowIsHashedAsItIs(byte[] left, byte[] right)
    {
        var reader = Reader();

        Assert.NotEqual(Write(reader, left), Write(reader, right));
    }

    [Fact]
    public void AMovedStringLiteralHashesAsItsText()
    {
        var before = Reader();
        var after = Reader("padding");
        var (literal, other) = (Literal(before, "literal"), Literal(before, "other"));

        Assert.NotEqual(literal, Literal(after, "literal"));
        Assert.Equal(Write(before, Ldstr(literal)), Write(after, Ldstr(Literal(after, "literal"))));
        Assert.NotEqual(Write(before, Ldstr(literal)), Write(before, Ldstr(other)));
    }

    // A token is an operand of the opcodes the specification says, and of no other.
    [Fact]
    public void TheOpcodesThatTakeATokenAreTheSpecifications()
    {
        var taking = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(field => (OpCode)field.GetValue(null)!)
            .Where(opcode => opcode.OpCodeType != OpCodeType.Nternal && opcode.OperandType is OperandType.InlineField or
                OperandType.InlineMethod or OperandType.InlineSig or OperandType.InlineString or OperandType.InlineTok or
                OperandType.InlineType)
            .Select(opcode => (opcode.Size, Value: (byte)opcode.Value))
            .ToHashSet();
        for (var value = 0; value <= 0xFF; value++)
        {
            Assert.True(taking.Contains((1, (byte)value)) == IlContentWriter.OneByteTakesToken((byte)value), $"0x{value:x2}");
            Assert.True(taking.Contains((2, (byte)value)) == IlContentWriter.TwoByteTakesToken((byte)value), $"0xfe 0x{value:x2}");
        }
    }

    // Every other token is written as what it names; one the end of the IL cuts off is taken as it is.
    [Fact]
    public void ATokenIsWrittenAsWhatItNames()
    {
        var reader = Reader();
        var (call, sizeOf) = (new byte[] { 0x28, 1, 0, 0, 0x0A }, new byte[] { 0xFE, 0x1C, 1, 0, 0, 0x01 });
        var names = new Entities();

        Assert.NotEqual(Write(reader, call, names), Write(reader, call, new Entities { Shift = 1 }));
        Assert.NotEqual(Write(reader, sizeOf, names), Write(reader, sizeOf, new Entities { Shift = 1 }));
        Assert.Equal(Write(reader, call[..3], names), Write(reader, call[..3], new Entities { Shift = 1 }));
    }

    // The token of the image's user string of the given text.
    private static int Literal(MetadataReader reader, string text)
    {
        var handle = MetadataTokens.UserStringHandle(1);
        while (reader.GetUserString(handle) != text) handle = reader.GetNextHandle(handle);
        return MetadataTokens.GetToken(handle);
    }

    private static byte[] Ldstr(int token) =>
        [0x72, (byte)token, (byte)(token >> 8), (byte)(token >> 16), (byte)(token >> 24), 0x2A];

    private static byte[] Write(MetadataReader reader, byte[] il, IEntityFingerprinter? entities = null)
    {
        var content = new ArrayBufferWriter<byte>();
        new IlContentWriter().Write(content, reader, il, entities ?? new Entities());
        return content.WrittenSpan.ToArray();
    }

    private static MetadataReader Reader(params string[] literalsBefore)
    {
        var metadata = new MetadataBuilder();
        foreach (var literal in literalsBefore) metadata.GetOrAddUserString(literal);
        metadata.GetOrAddUserString("literal");
        metadata.GetOrAddUserString("other");
        metadata.AddModule(0, metadata.GetOrAddString("Literals.dll"), default, default, default);
        return InputMetadata.Read(metadata);
    }

    private sealed class Entities : IEntityFingerprinter
    {
        public uint Shift { get; init; }

        public UInt128 Fingerprint(EntityHandle handle) => (uint)MetadataTokens.GetToken(handle) + Shift;
    }
}
