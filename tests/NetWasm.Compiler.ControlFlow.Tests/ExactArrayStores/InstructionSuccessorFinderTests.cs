// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.ExactArrayStores;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ExactArrayStores.ExactArrayFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.ExactArrayStores;

// Control goes to the next instruction unless the instruction ends the flow, and to its branch target.
public sealed class InstructionSuccessorFinderTests
{
    private readonly Dictionary<int, int> _indexes = new() { [10] = 0, [11] = 1, [12] = 2, [40] = 3 };
    private readonly InstructionSuccessorFinder _finder = new();

    [Fact]
    public void AnInstructionGoesToTheNextOne()
    {
        Assert.Equal([1], _finder.Find(At(10, CilOperation.Nop), 0, _indexes, 4));
    }

    [Fact]
    public void TheLastInstructionGoesNowhere()
    {
        Assert.Empty(_finder.Find(At(40, CilOperation.Nop), 3, _indexes, 4));
    }

    [Theory]
    [InlineData(CilOperation.Branch)]
    [InlineData(CilOperation.Leave)]
    [InlineData(CilOperation.Return)]
    [InlineData(CilOperation.Throw)]
    [InlineData(CilOperation.Rethrow)]
    [InlineData(CilOperation.EndFinally)]
    [InlineData(CilOperation.EndFilter)]
    public void AnInstructionThatEndsTheFlowGoesNotToTheNextOne(CilOperation operation)
    {
        Assert.Empty(_finder.Find(At(10, operation), 0, _indexes, 4));
    }

    [Fact]
    public void AnUnconditionalBranchGoesOnlyToItsTarget()
    {
        Assert.Equal([3], _finder.Find(At(10, CilOperation.Branch, new CilOperand.BranchTarget(40)), 0, _indexes, 4));
    }

    [Fact]
    public void AConditionalBranchGoesToTheNextInstructionThenItsTarget()
    {
        Assert.Equal([1, 3], _finder.Find(At(10, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(40)), 0, _indexes, 4));
    }

    [Fact]
    public void RejectsMissingInput()
    {
        Assert.Throws<ArgumentNullException>(() => _finder.Find(null!, 0, _indexes, 4));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(At(10, CilOperation.Nop), 0, null!, 4));
    }
}
