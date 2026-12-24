// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Tests;

using static DispatcherFixtures;

// How a case reaches the target it transitions to: a branch to the case below it when that is a block or an exit with no code,
// and otherwise by dispatching again.
public sealed class DispatcherTransitionPlannerTests
{
    private readonly DispatcherTransitionPlanner _planner = new();

    // Index 0 is a block, 1 an exit with no code, 2 an exit that runs code, 3 a block; the cases to plan from sit at 4.
    private readonly ImmutableArray<DispatcherCandidate> _candidates =
    [
        new(10, null, Block(10, null)),
        new(11, EmptyExit(11), null),
        new(12, PopulatedExit(12), null),
        new(13, null, Block(13, null)),
        new(14, null, Block(14, null)),
    ];

    private readonly Dictionary<int, int> _indices = new() { [10] = 0, [11] = 1, [12] = 2, [13] = 3, [14] = 4 };

    [Fact]
    public void RejectsMissingIndices() =>
        Assert.Throws<ArgumentNullException>(() => _planner.Plan(new StructuredBlockId(10), 4, _candidates, null!));

    [Fact]
    public void NoTargetIsNoTransition() => Assert.Null(_planner.Plan(null, 4, _candidates, _indices));

    [Fact]
    public void ATargetOfNoCaseDispatchesAgain()
    {
        var plan = _planner.Plan(new StructuredBlockId(99), 4, _candidates, _indices)!;

        Assert.Equal(new StructuredBlockId(99), plan.Target);
        Assert.Null(plan.DirectBranchDepth);
        Assert.False(plan.LeavesDispatcher);
    }

    // The depth is the cases between: a branch out of the table's block to the case that many blocks out.
    [Theory]
    [InlineData(10, 3U)]
    [InlineData(13, 0U)]
    public void ABlockBelowIsBranchedToDirectlyAndStaysInTheDispatcher(int target, uint depth)
    {
        var plan = _planner.Plan(new StructuredBlockId(target), 4, _candidates, _indices)!;

        Assert.Equal(depth, plan.DirectBranchDepth);
        Assert.False(plan.LeavesDispatcher);
    }

    [Fact]
    public void AnExitWithNoCodeBelowIsBranchedToDirectlyAndLeavesTheDispatcher()
    {
        var plan = _planner.Plan(new StructuredBlockId(11), 4, _candidates, _indices)!;

        Assert.Equal(2U, plan.DirectBranchDepth);
        Assert.True(plan.LeavesDispatcher);
    }

    [Fact]
    public void AnExitThatRunsCodeDispatchesAgain()
    {
        var plan = _planner.Plan(new StructuredBlockId(12), 4, _candidates, _indices)!;

        Assert.Null(plan.DirectBranchDepth);
        Assert.False(plan.LeavesDispatcher);
    }

    // A branch only reaches a case below the source's: a case at or above it is entered by dispatching.
    [Theory]
    [InlineData(14)]
    [InlineData(13)]
    public void ACaseAtOrAboveTheSourceDispatchesAgain(int target)
    {
        var plan = _planner.Plan(new StructuredBlockId(target), target == 14 ? 4 : 2, _candidates, _indices)!;

        Assert.Null(plan.DirectBranchDepth);
        Assert.False(plan.LeavesDispatcher);
    }
}
