// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Arrays.ElementRangeFixture;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

// The mark of a covered access's index: the array loaded again from its slot, on the array's line, and InBoundsIndex.Of
// for its element type.
public sealed class ElementIndexMarkerTests
{
    [Theory]
    [InlineData(CilOperation.LoadLocal)]
    [InlineData(CilOperation.LoadArgument)]
    public void LoadsTheArrayAgainAndCallsTheMark(CilOperation load)
    {
        var methods = new Methods();
        var array = new CilInstruction(40, 41, load, new CilOperand.Index(1)) { SequencePointOffset = 12 };

        var marked = new ElementIndexMarker(methods).Mark(array, LongType);

        Assert.Equal(2, marked.Length);
        Assert.Equal((load, new CilOperand.Index(1), (int?)12), (marked[0].Operation, marked[0].Operand, marked[0].SequencePointOffset));
        Assert.Equal((CilOperation.Call, (CilOperand)new CilOperand.MethodInstance(Mark), (int?)12),
            (marked[1].Operation, marked[1].Operand, marked[1].SequencePointOffset));
        Assert.Equal([(VectorLoopMethod.InBoundsIndex, LongType)], methods.Resolved);
    }

    [Fact]
    public void RejectsWhatItCannotMark()
    {
        var marker = new ElementIndexMarker(new Methods());
        Assert.Throws<ArgumentNullException>(() => new ElementIndexMarker(null!));
        Assert.Throws<ArgumentNullException>(() => marker.Mark(null!, IntType));
        Assert.Throws<ArgumentNullException>(() => marker.Mark(new CilInstruction(0, 1, CilOperation.LoadLocal, new CilOperand.Index(1)), null!));
        Assert.Throws<ArgumentException>(() => marker.Mark(new CilInstruction(0, 1, CilOperation.LoadNull, new CilOperand.None()), IntType));
    }
}
