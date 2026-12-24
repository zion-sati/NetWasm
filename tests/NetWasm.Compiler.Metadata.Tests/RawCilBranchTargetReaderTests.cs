// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Emit;

namespace NetWasm.Compiler.Metadata.Tests;

// A branch operand names a target by a signed displacement from the end of the instruction.
public sealed class RawCilBranchTargetReaderTests
{
    private readonly RawCilBranchTargetReader _reader = new();

    [Fact]
    public void ABranchTargetIsASignedDisplacementFromTheEndOfTheInstruction()
    {
        Assert.Equal<int>([0], Read(OpCodes.Br_S, [0x2b, 0xfe], 1, 1));
        Assert.Equal<int>([3], Read(OpCodes.Br_S, [0x2b, 1], 1, 1));
        Assert.Equal<int>([0], Read(OpCodes.Br, [0x38, 0xfb, 0xff, 0xff, 0xff], 1, 4));
        Assert.Equal<int>([6], Read(OpCodes.Leave, [0xdd, 1, 0, 0, 0], 1, 4));
    }

    [Fact]
    public void ASwitchNamesEveryOfItsTargetsFromTheEndOfTheInstruction()
    {
        // Two targets: -13 and +1, from the end of the instruction at 13.
        var targets = Read(OpCodes.Switch, [0x45, 2, 0, 0, 0, 0xf3, 0xff, 0xff, 0xff, 1, 0, 0, 0, 0x2a], 1, 12);

        Assert.Equal<int>([0, 14], targets);
    }

    [Fact]
    public void ASwitchWithNoTargetsNamesNone()
    {
        Assert.Empty(Read(OpCodes.Switch, [0x45, 0, 0, 0, 0], 1, 4));
    }

    [Fact]
    public void AnInstructionThatDoesNotBranchNamesNone()
    {
        Assert.Empty(Read(OpCodes.Ret, [0x2a], 1, 0));
        Assert.Empty(Read(OpCodes.Ldc_I4, [0x20, 1, 0, 0, 0], 1, 4));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ATargetBeforeTheBodyOrPastTheLargestOffsetIsRejected(bool overflow)
    {
        if (overflow)
        {
            Assert.Throws<BadImageFormatException>(() => Read(OpCodes.Br, [0x38, 0xff, 0xff, 0xff, 0x7f], 1, 4));
        }
        else
        {
            Assert.Throws<BadImageFormatException>(() => Read(OpCodes.Br_S, [0x2b, 0x80], 1, 1));
        }
    }

    private ImmutableArray<int> Read(OpCode code, byte[] bytes, int position, int size) =>
        _reader.Read(code, bytes, position, size);
}
