// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups;

// Where each continuation goes on and ends.
public sealed class ContinuationTargetPlannerTests
{
    private readonly ExceptionGroupSource _parent = Group(Finally(1, 5));
    private readonly ExceptionGroupSource _child = Group(Finally(2, 1));
    private readonly RecordingExtents _extents = new();

    [Fact]
    public void ATopLevelGroupsContinuationsMayRunToTheMethodsEnd()
    {
        var targets = Plan(_parent, [7, 8]);

        Assert.Equal([new(7, null, 107), new(8, null, 108)], targets);
        // The group's code ends at 7.
        Assert.Equal([("7", 7, 6, MethodEnd), ("8", 7, 6, MethodEnd)], _extents.Asked);
    }

    [Theory]
    [InlineData(1, 6)]
    [InlineData(5, 6)]
    [InlineData(6, MethodEnd)]
    [InlineData(0, MethodEnd)]
    public void ANestedGroupsContinuationInItsScopeEndsThere(int target, int outerEnd)
    {
        Plan(_child, [target]);

        Assert.Equal(outerEnd, Assert.Single(_extents.Asked).MethodEnd);
    }

    // A leave that leaves the parent too goes on in the parent's continuation, wherever the parent holds the group.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ALeaveOnThroughTheParentHasNoCodeHere(bool inTry)
    {
        Assert.Equal([new(8, null, null), new(5, null, 105)], Plan(_child, [8, 5], inTry: inTry, parentLeaves: [7, 8]));

        Assert.Equal("5", Assert.Single(_extents.Asked).Targets);
    }

    // Only the first continuation, into the loop but not to its exit or its next step, is reached by falling out of the group.
    [Fact]
    public void FallingOutOfTheGroupContinuesTheLoop()
    {
        var loop = Loop(header: 0, exit: 9, 7, 8);

        Assert.Equal([new(7, loop, null), new(8, loop, 108)], Plan(_parent, [7, 8], loop));
        Assert.Equal([new(9, loop, 109)], Plan(_parent, [9], loop));
        Assert.Equal([new(0, loop, 100)], Plan(_parent, [0], loop));
    }

    // A part of the parent's protected code has nothing to fall into, unless the parent's one range places it.
    [Theory]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    [InlineData(false, false, true)]
    public void APartsFirstContinuationHasCode(bool inTry, bool oneRange, bool falls)
    {
        var loop = Loop(header: 0, exit: 9, 7);

        Assert.Equal(falls, Assert.Single(Plan(_child, [7], loop, inTry, oneRange)).End is null);
    }

    [Fact]
    public void ItRequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new ContinuationTargetPlanner(null!, _extents));
        Assert.Throws<ArgumentNullException>(() => new ContinuationTargetPlanner(new FixedLoops(null), null!));
    }

    private ContinuationTarget[] Plan(ExceptionGroupSource group, int[] leaves, LoopRegion? loop = null,
        bool inTry = true, bool oneRange = false, int[]? parentLeaves = null) =>
        new ContinuationTargetPlanner(new FixedLoops(loop), _extents).Plan(
            Inputs(Tree(_parent, (_child, Protected(_parent) with { Kind = inTry ? ExceptionScopeKind.Protected : ExceptionScopeKind.Handler })),
                oneRange: oneRange ? new HashSet<ExceptionGroupSource> { _parent } : null, leaves: group == _parent ? [(group, leaves)] : [(_parent, parentLeaves ?? []), (group, leaves)]),
            group, 6);

    private sealed class FixedLoops(LoopRegion? loop) : IInternalLoopFinder
    {
        public LoopRegion? Find(ExceptionGroupInputs inputs, ExceptionGroupSource group, int target) => loop;
    }
}
