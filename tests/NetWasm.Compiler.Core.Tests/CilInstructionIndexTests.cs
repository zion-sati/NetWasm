// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Core.Tests;

public sealed class CilInstructionIndexTests
{
    private static readonly CilInstruction[] Body =
    [
        new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0)),
        new(1, 6, CilOperation.LoadInt32, new CilOperand.ConstantI4(7)),
        new(6, 7, CilOperation.Add, new CilOperand.None()),
        new(7, 8, CilOperation.Return, new CilOperand.None()),
    ];

    // Each instruction is found where it is; an offset the body does not have, or another instruction at an offset it
    // has, is not, and asking for its index is the caller's error.
    [Fact]
    public void FindsEachInstructionAndNoOther()
    {
        Assert.Equal([0, 1, 2, 3], Body.Select(instruction => CilInstructionIndex.Find([.. Body], instruction)));
        Assert.Equal(2, CilInstructionIndex.Of([.. Body], Body[2]));

        var missing = new CilInstruction(3, 4, CilOperation.Nop, new CilOperand.None());
        var other = Body[2] with { Operation = CilOperation.Subtract };
        Assert.Equal(-1, CilInstructionIndex.Find([.. Body], missing));
        Assert.Equal(-1, CilInstructionIndex.Find([.. Body], other));
        Assert.Equal(-1, CilInstructionIndex.Find([], Body[0]));
        Assert.Contains("IL_0003 (Nop)", Assert.Throws<InvalidOperationException>(() => CilInstructionIndex.Of([.. Body], missing)).Message,
            StringComparison.Ordinal);
        Assert.Throws<ArgumentNullException>(() => CilInstructionIndex.Find([.. Body], null!));
    }

    [Fact]
    public void FindsTheFirstInstructionFromAnOffsetOn()
    {
        Assert.Equal([0, 1, 2, 2, 2, 2, 2, 3, 4], Enumerable.Range(0, 9).Select(offset => CilInstructionIndex.At([.. Body], offset)));
        Assert.Equal(0, CilInstructionIndex.At([], 5));
    }
}
