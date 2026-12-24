// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.CheckedAccesses;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Wasm.Tests.CheckedAccesses.AccessBodies;
using static NetWasm.Compiler.Wasm.Tests.ImplicitThrows.ThrowBodies;

namespace NetWasm.Compiler.Wasm.Tests.CheckedAccesses;

public sealed class MemoryAccessScannerTests
{
    [Fact]
    public void EveryAccessIsFoundWithItsPlaceShapeAndOffset()
    {
        foreach (var instruction in All)
        {
            var code = At(instruction, 300);
            var access = Assert.Single(new MemoryAccessScanner().Scan(Body([0x01], code)));

            var opcode = instruction.Code.Length == 1 ? instruction.Code[0] : 0xFD00 + instruction.Code[1];
            Assert.Equal(new MemoryAccess(2, 2 + code.Length,
                new(opcode, MemoryAccessKind.Scalar, instruction.Size, instruction.Value, instruction.Result, instruction.HasLane ? 1 : -1),
                300, 0), access);
        }
    }

    [Fact]
    public void TheBulkInstructionsAreAccesses()
    {
        var accesses = new MemoryAccessScanner().Scan(Body([0xFC, 8, 5, 0], [0xFC, 10, 0, 0], [0xFC, 11, 0]));

        Assert.Equal(
            [
                new(1, 5, new(0xFC08, MemoryAccessKind.Initialize, 0, CliValueKind.Void, CliValueKind.Void, Segment: 5), 0, 0),
                new(5, 9, new(0xFC0A, MemoryAccessKind.Copy, 0, CliValueKind.Void, CliValueKind.Void), 0, 0),
                new(9, 12, new(0xFC0B, MemoryAccessKind.Fill, 0, CliValueKind.I4, CliValueKind.Void), 0, 0),
            ], accesses);
    }

    // Instructions beside the accesses in the encoding: memory.size and memory.grow, a saturating truncation, a v128
    // constant and addition, and a fence.
    [Fact]
    public void NothingElseIsAnAccess() =>
        Assert.Empty(new MemoryAccessScanner().Scan(Body(
            [0x3F, 0], [0x40, 0], [0xFC, 0], Value(CliValueKind.V128), [0xFD, 0x6E], [0xFE, 3, 0], [0x45], [0x41, 0x28, 0x1A])));

    // A call is a direct call or tail call, as the call sites count them; ref.func names a function and calls none.
    [Fact]
    public void AnAccessKnowsHowManyCallsPrecedeIt()
    {
        var load = At(All[0], 0);
        var accesses = new MemoryAccessScanner().Scan(Body(load, [0x10, 3], [0xD2, 3], load, [0x12, 3], load));

        Assert.Equal([0, 1, 2], accesses.Select(static access => access.CallsBefore));
    }

    // Whatever instruction the decoder comes to accept, one that names a memory is an access or is refused: a new memory
    // instruction cannot go unchecked. memory.size and memory.grow name the memory and access nothing.
    [Fact]
    public void EveryInstructionThatNamesAMemoryIsAnAccessOrRefused()
    {
        var found = 0;
        foreach (var opcode in Enumerable.Range(0, 0xFC).Except([0x3F, 0x40]).Select(static value => new[] { (byte)value })
            .Concat(new byte[] { 0xFC, 0xFD, 0xFE }.SelectMany(static prefix =>
                Enumerable.Range(0, 0x200).Select(number => (byte[])[prefix, .. Unsigned((uint)number)]))))
        {
            // Operands of zeros, but for the flag that makes a memory argument name its memory. The bulk instructions have
            // no such argument: the memory's index itself comes there.
            byte[] code = [.. opcode, opcode[0] == 0xFC ? (byte)0 : (byte)0x40, .. new byte[32]];
            var operands = ImmutableArray.CreateBuilder<WasmIndexOperand>();
            int end;
            try
            {
                end = WasmInstructionDecoder.Next(code, 0, operands);
            }
            catch (InvalidDataException)
            {
                continue;
            }
            if (!operands.Any(static operand => operand.Space == WasmIndexSpace.Memory)) continue;
            found++;
            if (opcode[0] == 0xFE)
                Assert.Throws<InvalidDataException>(() => new MemoryAccessScanner().Scan(Body(code[..end])));
            else
                Assert.True(new MemoryAccessScanner().Scan(Body(code[..end])).Length == 1, Convert.ToHexString(opcode));
        }

        // Every instruction of AccessBodies, the three bulk instructions, and the atomics.
        Assert.True(found > All.Length + 3, $"only {found} instructions name a memory");
    }

    // The alignment's flag says that a memory's index follows it.
    [Fact]
    public void AnAccessMayNameTheFirstMemory() =>
        Assert.Equal(9ul, Assert.Single(new MemoryAccessScanner().Scan(Body([0x28, 0x40, 0, 9]))).Offset);

    public static TheoryData<byte[], string> Refused => new()
    {
        { [0xFE, 0x10, 2, 0], "an atomic access" },
        { [0x28, 0x40, 1, 0], "an access to a second memory" },
        { [0xFC, 10, 0, 1], "an access to a second memory" },
    };

    [Theory]
    [MemberData(nameof(Refused))]
    public void AnAccessItCannotDescribeIsRefused(byte[] code, string what) =>
        Assert.Contains(what, Assert.Throws<InvalidDataException>(() => new MemoryAccessScanner().Scan(Body(code))).Message, StringComparison.Ordinal);
}
