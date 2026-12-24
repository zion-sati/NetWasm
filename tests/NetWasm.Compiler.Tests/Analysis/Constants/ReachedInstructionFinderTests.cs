// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

public sealed class ReachedInstructionFinderTests
{
    private readonly ReachedInstructionFinder _finder = new();

    [Fact]
    public void RejectsAMissingBody() => Assert.Throws<ArgumentNullException>(() => _finder.Find(null!));

    [Fact]
    public void CodeAfterAJumpIsReachedOnlyThroughABranch()
    {
        var found = _finder.Find(Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(3)),
            Instruction(2, CilOperation.Branch, new CilOperand.BranchTarget(5)),
            Instruction(3, CilOperation.Branch, new CilOperand.BranchTarget(5)),
            Instruction(4, CilOperation.Nop),
            Instruction(5, CilOperation.Return)));

        Assert.Equal([true, true, true, true, false, true], found.Reached);
        Assert.Equal([3, 5], found.Targets.Order());
    }

    // A branch in code control does not reach enters nothing.
    [Fact]
    public void AnUnreachedBranchsTargetIsNotEntered()
    {
        var found = _finder.Find(Body(
            Instruction(0, CilOperation.Return),
            Instruction(1, CilOperation.Branch, new CilOperand.BranchTarget(2)),
            Instruction(2, CilOperation.Return)));

        Assert.Equal([true, false, false], found.Reached);
        Assert.Empty(found.Targets);
    }

    [Fact]
    public void EveryRegionEntryIsReachedAndEntered()
    {
        var found = _finder.Find(Body(
            Instruction(0, CilOperation.Leave, new CilOperand.BranchTarget(5)),
            Instruction(1, CilOperation.Pop),
            Instruction(2, CilOperation.EndFilter),
            Instruction(3, CilOperation.Pop),
            Instruction(4, CilOperation.Leave, new CilOperand.BranchTarget(5)),
            Instruction(5, CilOperation.Return)) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Filter, 0, 1, 3, 2, null, 1)],
        });

        Assert.DoesNotContain(false, found.Reached);
        Assert.Equal([0, 1, 3, 5], found.Targets.Order());
    }
}
