// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups;

// The leave targets of every group, its children's first.
public sealed class ExceptionGroupLeaveTargetFinderTests
{
    [Fact]
    public void EachGroupTakesItsChildrensTargets()
    {
        var parent = Group(Finally(0, 4, 4, 3));
        var (inTry, inHandler) = (Group(Finally(1, 1)), Group(Finally(4, 1)));
        var tree = Tree(parent, (inTry, Protected(parent)), (inHandler, new(ExceptionScopeKind.Handler, 0, 4, 7)));
        var state = State();
        var targets = new Targets();

        var found = new ExceptionGroupLeaveTargetFinder(targets).Find(state, tree);

        Assert.Equal([10], found[parent]);
        Assert.Equal([11], found[inTry]);
        Assert.Equal([14], found[inHandler]);
        Assert.Equal(0, targets.Asked[^1].Try);
        Assert.Equal([(inTry, false, 11), (inHandler, true, 14)],
            targets.Asked[^1].Children.Select(child => (child.Group, child.InHandler, Assert.Single(child.Targets))));
        Assert.All(targets.Asked[..^1], call => Assert.Empty(call.Children));
    }

    // Each group's target is its try's offset past ten.
    private sealed class Targets : INormalLeaveTargetFinder
    {
        public List<(int Try, IReadOnlyCollection<NestedLeaveTargets> Children)> Asked { get; } = [];

        public int[] Find(ControlFlowStructuringState state, IEnumerable<CilExceptionRegion> regions,
            IReadOnlyCollection<NestedLeaveTargets> children)
        {
            var start = regions.Single().TryOffset;
            Asked.Add((start, children));
            return [10 + start];
        }
    }
}
