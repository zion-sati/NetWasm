// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Emit;

namespace NetWasm.Compiler.Metadata.Tests;

public sealed class RawCilInstructionReaderTests
{
    [Fact]
    public void ReadsFieldTokensWithoutInterpretingOperandBytesAsInstructions()
    {
        var bytes = new byte[] { 0x20, 0x7d, 0x7c, 0x7e, 0x80, 0x7d, 1, 0, 0, 4, 0x2a };

        var instructions = Read(RawCilReaders.Create(), bytes);

        Assert.Equal([0, 5, 10], instructions.Select(instruction => instruction.Offset));
        Assert.Equal([OpCodes.Ldc_I4, OpCodes.Stfld, OpCodes.Ret], instructions.Select(instruction => instruction.OpCode));
        Assert.Null(instructions[0].Token);
        Assert.Equal(0x04000001, instructions[1].Token);
        Assert.Null(instructions[2].Token);
    }

    [Theory]
    [InlineData(0x0e, 1)]
    [InlineData(0x1f, 1)]
    [InlineData(0x2b, 1)]
    [InlineData(0x20, 4)]
    [InlineData(0x22, 4)]
    [InlineData(0x23, 8)]
    [InlineData(0x21, 8)]
    [InlineData(0xfe09, 2)]
    [InlineData(0xfe12, 1)]
    [InlineData(0xfe00, 0)]
    public void ReadsAllOperandWidthsIncludingInstructionsOutsideTheExecutableSubset(int code, int size)
    {
        var prefix = code > byte.MaxValue ? new byte[] { 0xfe, (byte)code } : [(byte)code];
        byte[] bytes = [.. prefix, .. new byte[size], 0x2a];

        var instructions = Read(RawCilReaders.Create(), bytes);

        Assert.Equal(2, instructions.Length);
        Assert.Equal(unchecked((short)code), instructions[0].OpCode.Value);
        Assert.Equal(prefix.Length + size, instructions[1].Offset);
        Assert.Equal(OpCodes.Ret, instructions[1].OpCode);
    }

    // The reader asks for an instruction's targets where its operand is: its position and size, after the opcode.
    [Fact]
    public void AsksForTheBranchTargetsOfEachInstructionByItsOperand()
    {
        var targets = new RecordedTargets([7, 9]);
        var reader = new RawCilInstructionReader(targets);

        var instructions = reader.Read([0x2b, 0, 0x20, 1, 2, 3, 4, 0x45, 1, 0, 0, 0, 5, 0, 0, 0, 0x2a]);

        Assert.Equal([(OpCodes.Br_S, 1, 1), (OpCodes.Ldc_I4, 3, 4), (OpCodes.Switch, 8, 8), (OpCodes.Ret, 17, 0)],
            targets.Asked);
        Assert.All(instructions, instruction => Assert.Equal<int>([7, 9], instruction.BranchTargets));
    }

    // An entity's token and a literal's are apart, since a literal is in no table.
    [Fact]
    public void ALiteralHasATokenOfItsOwn()
    {
        var instructions = Read(RawCilReaders.Create(), [0x72, 5, 0, 0, 0x70, 0x28, 1, 0, 0, 0x0a, 0x2a]);

        Assert.Equal([(null, 0x70000005), (0x0a000001, null), (null, null)],
            instructions.Select(static instruction => (instruction.Token, instruction.StringToken)));
    }

    [Fact]
    public void AMissingBranchTargetReaderIsRejected() =>
        Assert.Throws<ArgumentNullException>(() => new RawCilInstructionReader(null!));

    [Fact]
    public void SkipsEverySwitchTarget()
    {
        var instructions = Read(RawCilReaders.Create(),
            [0x45, 2, 0, 0, 0, 0x7d, 0, 0, 0, 0x7c, 0, 0, 0, 0x2a]);

        Assert.Equal(2, instructions.Length);
        Assert.Equal(OpCodes.Switch, instructions[0].OpCode);
        Assert.Equal(13, instructions[1].Offset);
    }

    [Theory]
    [InlineData(0x28)]
    [InlineData(0x8d)]
    [InlineData(0xd0)]
    public void PreservesMethodTypeAndGeneralMetadataTokens(int code)
    {
        var instruction = Assert.Single(Read(RawCilReaders.Create(), [(byte)code, 1, 2, 3, 4]));

        Assert.Equal(0x04030201, instruction.Token);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void RejectsUnknownTruncatedAndMalformedOperands(int shape)
    {
        byte[] bytes = shape switch
        {
            0 => [0xfe],
            1 => [0xfe, 0xff],
            2 => [0x7d, 1],
            3 => [0x45, 1],
            4 => [0x45, 0xff, 0xff, 0xff, 0xff],
            _ => [0x45, 1, 0, 0, 0],
        };

        Assert.Throws<BadImageFormatException>(() => Read(RawCilReaders.Create(), bytes));
    }

    [Fact]
    public void EmptyBodyHasNoInstructions() => Assert.Empty(Read(RawCilReaders.Create(), []));

    private static ImmutableArray<RawCilInstruction> Read<TReader>(TReader reader, byte[] bytes)
        where TReader : IRawCilInstructionReader => reader.Read(bytes);

    private sealed class RecordedTargets(int[] targets) : IRawCilBranchTargetReader
    {
        public List<(OpCode Code, int Position, int Size)> Asked { get; } = [];

        public ImmutableArray<int> Read(OpCode code, ReadOnlySpan<byte> bytes, int position, int size)
        {
            Asked.Add((code, position, size));
            return [.. targets];
        }
    }
}
