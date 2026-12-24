// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class WasmInstructionDecoderTests
{
    // Every instruction the decoder covers, each with the indices it encodes.
    private static readonly (byte[] Bytes, (WasmIndexSpace Space, uint Index)[] Indices)[] Instructions =
    [
        ([0x00], []), ([0x01], []), ([0x05], []), ([0x0A], []), ([0x0B], []), ([0x0F], []), ([0x19], []),
        ([0x1A], []), ([0x1B], []), ([0xD1], []), ([0xD3], []), ([0xD4], []),
        ([0x02, 0x40], []), ([0x03, 0x7F], []), ([0x04, 0x05], [(WasmIndexSpace.Type, 5)]), ([0x06, 0x40], []),
        ([0x07, 0x01], [(WasmIndexSpace.Tag, 1)]), ([0x08, 0x02], [(WasmIndexSpace.Tag, 2)]),
        ([0x09, 0x00], []), ([0x0C, 0x01], []), ([0x0D, 0x00], []), ([0x18, 0x00], []), ([0xD5, 0x00], []),
        ([0xD6, 0x00], []), ([0x0E, 0x01, 0x00, 0x01], []),
        ([0x10, 0x03], [(WasmIndexSpace.Function, 3)]), ([0x12, 0x04], [(WasmIndexSpace.Function, 4)]),
        ([0xD2, 0x05], [(WasmIndexSpace.Function, 5)]),
        ([0x11, 0x02, 0x00], [(WasmIndexSpace.Type, 2), (WasmIndexSpace.Table, 0)]),
        ([0x13, 0x03, 0x01], [(WasmIndexSpace.Type, 3), (WasmIndexSpace.Table, 1)]),
        ([0x14, 0x04], [(WasmIndexSpace.Type, 4)]), ([0x15, 0x06], [(WasmIndexSpace.Type, 6)]),
        ([0x1C, 0x02, 0x7F, 0x7E], []),
        ([0x1F, 0x40, 0x04, 0x00, 0x01, 0x00, 0x01, 0x02, 0x00, 0x02, 0x00, 0x03, 0x01],
            [(WasmIndexSpace.Tag, 1), (WasmIndexSpace.Tag, 2)]),
        ([0x20, 0x00], []), ([0x21, 0x01], []), ([0x22, 0x02], []),
        ([0x23, 0x05], [(WasmIndexSpace.Global, 5)]), ([0x24, 0x06], [(WasmIndexSpace.Global, 6)]),
        ([0x25, 0x01], [(WasmIndexSpace.Table, 1)]), ([0x26, 0x02], [(WasmIndexSpace.Table, 2)]),
        ([0x3F, 0x00], [(WasmIndexSpace.Memory, 0)]), ([0x40, 0x01], [(WasmIndexSpace.Memory, 1)]),
        ([0x41, 0x7F], []), ([0x42, 0x80, 0x01], []), ([0x43, 1, 2, 3, 4], []), ([0x44, 1, 2, 3, 4, 5, 6, 7, 8], []),
        ([0xD0, 0x70], []), ([0xD0, 0x07], [(WasmIndexSpace.Type, 7)]),
        ([0x28, 0x02, 0x08], []), ([0x3E, 0x42, 0x01, 0x00], [(WasmIndexSpace.Memory, 1)]), ([0x6A], []),
        ([0xFC, 0x00], []), ([0xFC, 0x08, 0x03, 0x00], [(WasmIndexSpace.Data, 3), (WasmIndexSpace.Memory, 0)]),
        ([0xFC, 0x09, 0x04], [(WasmIndexSpace.Data, 4)]),
        ([0xFC, 0x0A, 0x00, 0x01], [(WasmIndexSpace.Memory, 0), (WasmIndexSpace.Memory, 1)]),
        ([0xFC, 0x0B, 0x00], [(WasmIndexSpace.Memory, 0)]),
        ([0xFC, 0x0C, 0x01, 0x00], [(WasmIndexSpace.Element, 1), (WasmIndexSpace.Table, 0)]),
        ([0xFC, 0x0D, 0x02], [(WasmIndexSpace.Element, 2)]),
        ([0xFC, 0x0E, 0x00, 0x01], [(WasmIndexSpace.Table, 0), (WasmIndexSpace.Table, 1)]),
        ([0xFC, 0x0F, 0x00], [(WasmIndexSpace.Table, 0)]), ([0xFC, 0x10, 0x01], [(WasmIndexSpace.Table, 1)]),
        ([0xFC, 0x11, 0x02], [(WasmIndexSpace.Table, 2)]),
        ([0xFD, 0x00, 0x04, 0x00], []), ([0xFD, 0x5C, 0x02, 0x00], []),
        ([0xFD, 0x0D, .. Enumerable.Range(0, 16).Select(lane => (byte)lane)], []), ([0xFD, 0x15, 0x03], []),
        ([0xFD, 0x54, 0x40, 0x01, 0x00, 0x01], [(WasmIndexSpace.Memory, 1)]), ([0xFD, 0x6E], []), ([0xFD, 0x0E], []), ([0xFD, 0x23], []),
        ([0xFE, 0x03, 0x00], []), ([0xFE, 0x10, 0x02, 0x00], []),
    ];

    // Between two nops, each instruction ends where its bytes do and gives its indices in order.
    [Fact]
    public void EveryInstructionGivesItsIndicesAndItsEnd()
    {
        Assert.All(Instructions, instruction =>
        {
            var operands = ImmutableArray.CreateBuilder<WasmIndexOperand>();
            byte[] body = [0x01, .. instruction.Bytes, 0x01];

            Assert.Equal(1 + instruction.Bytes.Length, WasmInstructionDecoder.Next(body, 1, operands));
            Assert.Equal(instruction.Indices, operands.Select(operand => (operand.Space, operand.Index)));
            Assert.All(operands, operand => Assert.Equal(operand.Index, body[operand.Offset]));
            Assert.All(operands, operand => Assert.Equal(1, operand.Length));
        });
    }

    // Block types and heap types encode their type index as a signed 33-bit number, the others as an unsigned one.
    [Fact]
    public void OnlyABlockTypeAndAHeapTypeEncodeASignedIndex()
    {
        Assert.True(Assert.Single(Operands(0x02, 0x05)).IsSigned33);
        Assert.True(Assert.Single(Operands(0xD0, 0x05)).IsSigned33);
        Assert.False(Assert.Single(Operands(0x14, 0x05)).IsSigned33);
    }

    // The operands the caller already holds stay.
    [Fact]
    public void OperandsAreAdded()
    {
        var operands = ImmutableArray.CreateBuilder<WasmIndexOperand>();

        WasmInstructionDecoder.Next([0x10, 0x03, 0x10, 0x04], 0, operands);
        WasmInstructionDecoder.Next([0x10, 0x03, 0x10, 0x04], 2, operands);

        Assert.Equal([3u, 4u], operands.Select(operand => operand.Index));
    }

    [Theory]
    [InlineData(new byte[] { 0xFB, 0x00 }, "opcode 0xfb at byte 0")]
    [InlineData(new byte[] { 0xFC, 0x20 }, "0xFC subopcode 32 at byte 0")]
    [InlineData(new byte[] { 0xFE, 0x4F }, "0xFE subopcode 79 at byte 0")]
    [InlineData(new byte[] { 0xFE, 0x03, 0x01 }, "an atomic.fence ordering at byte 0")]
    [InlineData(new byte[] { 0x1F, 0x40, 0x01, 0x07 }, "a try_table catch kind at byte 3")]
    [InlineData(new byte[] { 0x02, 0x63 }, "a GC reference block type at byte 1")]
    [InlineData(new byte[] { 0x02, 0x64 }, "a GC reference block type at byte 1")]
    [InlineData(new byte[] { 0x1C, 0x01, 0x63 }, "a GC reference value type at byte 2")]
    public void AnInstructionOutsideTheCoveredSetIsRejected(byte[] body, string what)
    {
        var error = Assert.Throws<InvalidDataException>(
            () => WasmInstructionDecoder.Next(body, 0, ImmutableArray.CreateBuilder<WasmIndexOperand>()));

        Assert.Equal($"The function body has {what}, which unit relocation cannot decode.", error.Message);
    }

    private static ImmutableArray<WasmIndexOperand> Operands(params byte[] instruction)
    {
        var operands = ImmutableArray.CreateBuilder<WasmIndexOperand>();
        WasmInstructionDecoder.Next(instruction, 0, operands);
        return operands.ToImmutable();
    }
}
