// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;
using NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

// What the structurer gives its actors, and the order it builds the top-level groups in.
public sealed class ExceptionGroupStructurerTests
{
    private readonly ControlFlowStructuringState _state = State();
    private readonly ExceptionGroupSource _parent = Group(Finally(1, 3));
    private readonly ExceptionGroupSource _inTry = Group(Finally(2, 1));
    private readonly ExceptionGroupSource _inHandler = Group(Finally(4, 1));
    private readonly ExceptionGroupSource _after = Group(Finally(7, 1));

    [Fact]
    public void NoRegionsAreNoGroups() =>
        Assert.Empty(new ExceptionGroupStructurer(new Actors(null!), new Actors(null!), new Actors(null!), new Actors(null!), new Actors(null!), new Actors(null!))
            .Structure(_state, []));

    [Fact]
    public void TopLevelGroupsAreBuiltLastFirstAndNamedByTheirTrys()
    {
        var actors = new Actors(new([_parent, _inTry, _inHandler, _after], [_parent, _after],
            new Dictionary<ExceptionGroupSource, ExceptionGroupSource[]> { [_parent] = [_inTry, _inHandler], [_inTry] = [], [_inHandler] = [], [_after] = [] },
            new Dictionary<ExceptionGroupSource, ExceptionGroupPlacement>
            {
                [_inTry] = new(_parent, Protected(_parent)),
                [_inHandler] = new(_parent, new(ExceptionScopeKind.Handler, 0, 4, 5)),
            }));

        var groups = new ExceptionGroupStructurer(actors, actors, actors, actors, actors, actors).Structure(_state, [Finally(1, 3)]);

        Assert.Equal([1, 7], groups.Select(group => group.TryOffset));
        Assert.Equal(["7 to 10 sees ", "1 to 7 sees 7"], actors.Built);
        Assert.Equal([1, 7], _state.ExceptionGroupsByEntry.Keys.Order());
        Assert.Same(groups[0], _state.ExceptionGroupsByEntry[1]);
        // Only the child in the protected code divides it.
        Assert.Equal([(1, "2"), (2, ""), (4, ""), (7, "")],
            actors.NestedFlows!.Select(flow => (flow.Source.TryOffset, string.Join(",", flow.ProtectedChildren.Select(child => child.TryOffset)))));
    }

    private sealed class Actors(ExceptionGroupTree tree) : IExceptionGroupSourceReader, IExceptionGroupTreeBuilder, INestedFlowClassifier,
        ILoopCrossedPartFinder, IExceptionGroupLeaveTargetFinder, IExceptionGroupBuilder
    {
        private readonly ExceptionGroupSource[] _sources = [];
        private readonly HashSet<ExceptionGroupSource> _nested = [new(20, 1, [])];
        private readonly HashSet<ExceptionGroupSource> _crossed = [new(21, 1, [])];
        private readonly Dictionary<ExceptionGroupSource, int[]> _leaves = [];

        public List<string> Built { get; } = [];

        public IReadOnlyList<NestedFlowGroup>? NestedFlows { get; private set; }

        public ExceptionGroupSource[] Read(ControlFlowGraph graph, ImmutableArray<CilExceptionRegion> regions) => _sources;

        public ExceptionGroupTree Build(IReadOnlyList<ExceptionGroupSource> groups)
        {
            Assert.Same(_sources, groups);
            return tree;
        }

        public IReadOnlySet<ExceptionGroupSource> Classify(ControlFlowStructuringState state, IReadOnlyList<NestedFlowGroup> groups)
        {
            NestedFlows = groups;
            return _nested;
        }

        public IReadOnlySet<ExceptionGroupSource> Find(ControlFlowStructuringState state, IReadOnlyList<NestedFlowGroup> groups)
        {
            Assert.Same(NestedFlows, groups);
            return _crossed;
        }

        public IReadOnlyDictionary<ExceptionGroupSource, int[]> Find(ControlFlowStructuringState state, ExceptionGroupTree found) => _leaves;

        public IEnumerable<HeapCall<StructuredExceptionGroupDraft>> Build(ExceptionGroupInputs inputs, ExceptionGroupSource group,
            int continuationBoundary, HeapRecursion<StructuredExceptionGroupDraft> recursion)
        {
            Assert.Equal((inputs.Tree, inputs.LeaveTargets, inputs.MethodEnd), (tree, _leaves, MethodEnd));
            Assert.Equal([.. _nested, .. _crossed], inputs.OneRangeGroups);
            Built.Add($"{group.TryOffset} to {continuationBoundary} sees {string.Join(",", inputs.State.ExceptionGroupsByEntry.Keys)}");
            yield return HeapCall.Return(DraftOf(group));
        }
    }
}
