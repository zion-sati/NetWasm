// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups;

// Whether a group's continuations need a dispatcher.
public sealed class ContinuationDispatchPlannerTests
{
    private readonly ExceptionGroupSource _parent = Group(Finally(1, 4));
    private readonly ExceptionGroupSource _child = Group(Finally(2, 1));
    private readonly ControlFlowStructuringState _state = State();
    private readonly Terminals _terminals = new();
    private readonly RecordingExtents _extents = new();

    // The first continuation follows the group's code and the second returns, so only the third is looked at.
    [Fact]
    public void ContinuationsThatCannotRunOnOwnTheirBlocks()
    {
        _terminals.Closed[8] = [8, 9];

        Assert.Null(Plan(_parent, [6, 7, 8], returns: 7));

        Assert.Equal([(8, 108, "6,7", 1, 5)], _terminals.Asked);
        Assert.Equal([8, 9], _state.ContinuationOwnedBlocks.Order());
        Assert.Empty(_extents.Asked);
    }

    [Fact]
    public void OneThatMayRunOnGivesThemAllADispatcher()
    {
        _terminals.Closed[7] = [7];

        var dispatcher = Plan(_parent, [6, 7, 8]);

        Assert.Equal([6, 7, 8], dispatcher!.Targets);
        Assert.Equal((6, 106), (dispatcher.Extent, dispatcher.End));
        // The group's code ends at 6 and the boundary is 9.
        Assert.Equal([("6,7,8", 6, 9, MethodEnd)], _extents.Asked);
        Assert.Empty(_state.ContinuationOwnedBlocks);
    }

    [Fact]
    public void ANestedGroupOrOneInALoopOrWithOneContinuationNeedsNone()
    {
        Assert.Null(Plan(_child, [6, 7]));
        Assert.Null(Plan(_parent, [6, 7], loop: Loop(header: 0, exit: 9, 7)));
        Assert.Null(Plan(_parent, [6]));

        Assert.Empty(_terminals.Asked);
    }

    private PendingContinuationDispatcher? Plan(ExceptionGroupSource group, int[] offsets, int returns = -1, LoopRegion? loop = null) =>
        new ContinuationDispatchPlanner(new Returns(returns), _terminals, _extents).Plan(
            Inputs(Tree(_parent, (_child, Protected(_parent))), _state), group, 9,
            [.. offsets.Select(offset => new ContinuationTarget(offset, offset == 7 ? loop : null, 100 + offset))],
            [.. offsets.Select(offset => new StructuredExceptionContinuationDraft(offset, Code(offset)))]);

    // The code of one number returns.
    private sealed class Returns(int code) : IReturnContinuationClassifier
    {
        public bool Classify(StructuredSequenceDraft body) => ((StructuredLabelBranchDraft)body.Regions[0]).TargetBlock == code;
    }

    private sealed class Terminals : ITerminalContinuationFinder
    {
        public Dictionary<int, ImmutableHashSet<int>> Closed { get; } = [];

        public List<(int Target, int End, string Others, int Start, int ProtectedEnd)> Asked { get; } = [];

        public ImmutableHashSet<int>? Find(ControlFlowGraph graph, int target, int end, IReadOnlyCollection<int> otherTargets,
            int protectedStart, int protectedEnd)
        {
            Asked.Add((target, end, string.Join(",", otherTargets), protectedStart, protectedEnd));
            return Closed.GetValueOrDefault(target);
        }
    }
}
