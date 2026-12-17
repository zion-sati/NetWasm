// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

public sealed class ExceptionGroupStructurerCoverageTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyBuildsGroupsWithReachableProtectedCode(bool includeLiveGroup)
    {
        var regions = ImmutableArray.Create(
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 1, 1, 2, 1, null, null),
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 6, 1, 7, 1, null, null));
        var state = CreateState(regions, includeLiveGroup ? [0, 6, 7, 9] : [0, 9]);
        var ranges = new EmptyBlockRangeStructurer();
        var structurer = Assert.IsAssignableFrom<IExceptionGroupStructurer>(new ExceptionGroupStructurer(
            new ExceptionScopeFinder(),
            new UnusedLoopContinuationBuilder(),
            new NonNestedFlowClassifier(),
            ranges,
            new FixedNormalLeaveTargetFinder([]),
            new TerminalContinuationFinder(),
            new BoundaryContinuationExtentFinder()));

        var groups = structurer.Structure(state, regions);

        Assert.Equal(includeLiveGroup ? 1 : 0, groups.Length);
        Assert.Equal(includeLiveGroup ? 2 : 0, ranges.Starts.Count);
        if (includeLiveGroup)
        {
            Assert.Equal(6, Assert.Single(groups).TryOffset);
            Assert.Collection(ranges.Starts,
                start => Assert.Equal(6, start),
                start => Assert.Equal(7, start));
        }
        Assert.Equal(regions, state.Graph.MethodBody.ExceptionRegions);
    }

    [Fact]
    public void IrreducibleControlFlowErrorsRetainTheMethodAndReason()
    {
        var state = CreateState([]);

        var exception = new IrreducibleControlFlowExceptionFactory()
            .Create(state, "broken flow");

        Assert.Equal(DiagnosticCode.IrreducibleControlFlow, exception.Diagnostic.Code);
        Assert.Contains("broken flow", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Method", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BuildsNestedProtectedGroupsAndDispatchedContinuations(
        bool targetAfterBoundary)
    {
        var regions = ImmutableArray.Create(
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 4, 4, 1, null, null),
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 1, 1, 2, 1, null, null),
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 4, 1, 4, 1, null, null),
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 6, 1, 7, 1, null, null));
        var state = CreateState(regions);
        var targets = targetAfterBoundary ? new[] { 5, 7 } : new[] { 5, 6 };
        var structurer = new ExceptionGroupStructurer(
            new ExceptionScopeFinder(),
            new UnusedLoopContinuationBuilder(),
            new NonNestedFlowClassifier(),
            new EmptyBlockRangeStructurer(),
            new FixedNormalLeaveTargetFinder(targets),
            new TerminalContinuationFinder(),
            new BoundaryContinuationExtentFinder());

        var groups = structurer.Structure(state, regions);

        var parent = groups[0];
        Assert.Null(parent.ContinuationDispatcher);
        Assert.Equal(targets, parent.PendingContinuationDispatcher!.Targets);
        Assert.All(parent.NormalContinuations, continuation =>
            Assert.Empty(continuation.Body.Regions));
        Assert.Equal(targetAfterBoundary, parent.ContinuationJoinBlock is null);
    }

    // Continuations that run past the boundary give the dispatcher the method's blocks up to its end and join nothing:
    // the code after the dispatcher is not where all of them go.
    [Fact]
    public void ContinuationsRunningPastTheBoundaryDispatchToTheMethodEndWithoutAJoin()
    {
        var regions = ImmutableArray.Create(
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 4, 4, 1, null, null),
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 1, 1, 2, 1, null, null),
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 4, 1, 4, 1, null, null),
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 6, 1, 7, 1, null, null));
        var state = CreateState(regions);
        var structurer = new ExceptionGroupStructurer(
            new ExceptionScopeFinder(),
            new UnusedLoopContinuationBuilder(),
            new NonNestedFlowClassifier(),
            new EmptyBlockRangeStructurer(),
            new FixedNormalLeaveTargetFinder([5, 6]),
            new TerminalContinuationFinder(),
            new BoundaryContinuationExtentFinder(runsPast: true));

        var parent = structurer.Structure(state, regions)[0];

        Assert.Equal(state.Graph.MethodBody.Instructions[^1].NextOffset, parent.PendingContinuationDispatcher!.End);
        Assert.Null(parent.ContinuationJoinBlock);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyProtectedRegionsInTheLoopBodyUseLoopContinuations(bool entryInsideBody)
    {
        var regions = ImmutableArray.Create(
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null));
        var state = CreateState(regions);
        var loop = new LoopRegion(3, 3, 3, 2, 5,
            [3], entryInsideBody ? [0, 3] : [3], entryInsideBody ? [2] : [0, 2]);
        state.LoopsByHeader.Add(loop.Header, loop);
        var loopContinuations = new RecordingLoopContinuationBuilder();
        var structurer = new ExceptionGroupStructurer(
            new ExceptionScopeFinder(),
            loopContinuations,
            new NonNestedFlowClassifier(),
            new EmptyBlockRangeStructurer(),
            new FixedNormalLeaveTargetFinder([2, 5]),
            new TerminalContinuationFinder(),
            new BoundaryContinuationExtentFinder());

        var group = Assert.Single(structurer.Structure(state, regions));

        if (entryInsideBody)
        {
            Assert.Equal([5], loopContinuations.Targets);
            Assert.Null(group.PendingContinuationDispatcher);
            Assert.Empty(group.NormalContinuations[0].Body.Regions);
            Assert.IsType<StructuredLoopBreakDraft>(
                Assert.Single(group.NormalContinuations[1].Body.Regions));
        }
        else
        {
            Assert.Empty(loopContinuations.Targets);
            Assert.Equal([2, 5], group.PendingContinuationDispatcher!.Targets);
            Assert.All(group.NormalContinuations, continuation => Assert.Empty(continuation.Body.Regions));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NestedContinuationsInsideTheParentDoNotUseEnclosingLoopLabels(bool targetInsideParent)
    {
        // A loop (header 7) encloses a parent try (1..4) whose protected code holds a child try
        // (2). A child continuation that stays in the parent runs before the parent's finally,
        // so it must not route through the enclosing loop's labels; one that leaves the parent
        // too (offset 6) runs in the parent's continuation and still may.
        var regions = ImmutableArray.Create(
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 1, 4, 5, 1, null, null),
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 2, 1, 3, 1, null, null));
        var state = CreateState(regions);
        var loop = new LoopRegion(7, 7, 7, 8, 9, [7], [1, 2, 3, 4, 5, 6, 7], [8]);
        state.LoopsByHeader.Add(loop.Header, loop);
        var childTarget = targetInsideParent ? 4 : 6;
        var loopContinuations = new RecordingLoopContinuationBuilder();
        var ranges = new EmptyBlockRangeStructurer();
        var structurer = new ExceptionGroupStructurer(
            new ExceptionScopeFinder(),
            loopContinuations,
            new NonNestedFlowClassifier(),
            ranges,
            new LeaveTargetsByTry(new Dictionary<int, int[]> { [1] = [6], [2] = [childTarget] }),
            new TerminalContinuationFinder(),
            new BoundaryContinuationExtentFinder());

        structurer.Structure(state, regions);

        if (targetInsideParent)
        {
            Assert.DoesNotContain(childTarget, loopContinuations.Targets);
            Assert.Contains(childTarget, ranges.Starts);
        }
        else
        {
            Assert.Contains(childTarget, loopContinuations.Targets);
        }
    }

    [Theory]
    [InlineData(6, 7)]
    [InlineData(8, 10)]
    public void NestedContinuationsPastTheNextChildEndAtTheirScopeUnlessTheyLeaveIt(int childTarget, int outerEnd)
    {
        // A parent try (1..6) holds two child trys (2 and 4). The first child leaves past the second, to 6, which is
        // still in the parent's protected code: its code ends where that code does (7), as code past it is reached only
        // by leaving the parent. A leave to 8 leaves the parent too and may run to the method's end (10).
        var regions = ImmutableArray.Create(
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 1, 6, 7, 1, null, null),
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 2, 1, 3, 1, null, null),
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 4, 1, 5, 1, null, null));
        var state = CreateState(regions);
        var extents = new RecordingContinuationExtentFinder();
        var structurer = new ExceptionGroupStructurer(
            new ExceptionScopeFinder(),
            new UnusedLoopContinuationBuilder(),
            new NonNestedFlowClassifier(),
            new EmptyBlockRangeStructurer(),
            new LeaveTargetsByTry(new Dictionary<int, int[]> { [1] = [8], [2] = [childTarget], [4] = [6] }),
            new TerminalContinuationFinder(),
            extents);

        structurer.Structure(state, regions);

        var firstChild = extents.Calls.Single(call => call.Targets.SequenceEqual([childTarget]) && call.Start == 4);
        Assert.Equal((4, outerEnd), (firstChild.Boundary, firstChild.OuterEnd));
        // The second child, whose leave stays before its boundary (the scope's end), and the parent, at the top level.
        Assert.Contains((7, 7), extents.Calls.Where(call => call.Start == 6).Select(call => (call.Boundary, call.OuterEnd)));
        Assert.Contains((10, 10), extents.Calls.Where(call => call.Start == 8).Select(call => (call.Boundary, call.OuterEnd)));
    }

    [Fact]
    public void ChildContinuationsPlaceTheLaterChildrenOfTheirScope()
    {
        // The first child's continuation (to 6) runs past the second child's try (4): while it is structured, block 4
        // names the second child's group, so the range places it there rather than running through its blocks. The
        // second child's own continuation sees no other child, and none is left named once the children are built.
        var regions = ImmutableArray.Create(
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 1, 6, 7, 1, null, null),
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 2, 1, 3, 1, null, null),
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 4, 1, 5, 1, null, null));
        var state = CreateState(regions);
        var ranges = new EntryRecordingBlockRangeStructurer();
        var structurer = new ExceptionGroupStructurer(
            new ExceptionScopeFinder(),
            new UnusedLoopContinuationBuilder(),
            new NonNestedFlowClassifier(),
            ranges,
            new LeaveTargetsByTry(new Dictionary<int, int[]> { [1] = [8], [2] = [6], [4] = [7] }),
            new TerminalContinuationFinder(),
            new BoundaryContinuationExtentFinder());

        var parent = Assert.Single(structurer.Structure(state, regions));

        var firstChild = ranges.NamedGroups[6];
        Assert.Equal(4, Assert.Single(firstChild).Value.TryOffset);
        Assert.Equal(4, firstChild.Single().Key);
        Assert.Empty(ranges.NamedGroups[7]);
        Assert.Equal([parent.TryOffset], state.ExceptionGroupsByEntry.Values.Select(group => group.TryOffset));
    }

    private static ControlFlowStructuringState CreateState(
        ImmutableArray<CilExceptionRegion> regions,
        ImmutableHashSet<int>? reachable = null)
    {
        var instructions = Enumerable.Range(0, 10)
            .Select(offset => new CilInstruction(
                offset,
                offset + 1,
                offset == 9 ? CilOperation.Return : CilOperation.Nop,
                new CilOperand.None()))
            .ToImmutableArray();
        var method = new MethodDefinitionModel(
            new EntityKey(default, 1),
            new EntityKey(default, 2),
            "Method",
            true,
            MethodSignatureModel.Create(CliValueKind.Void),
            1);
        var body = new CilMethodBody(method, 0, [], instructions)
        {
            ExceptionRegions = regions,
        };
        var blocks = instructions
            .Select((instruction, index) => new BasicBlock(index, index, [instruction]))
            .ToImmutableArray();
        var emptyEdges = blocks.ToImmutableDictionary(
            block => block.Index,
            _ => ImmutableArray<int>.Empty);
        var graph = new ControlFlowGraph(
            body,
            blocks,
            emptyEdges,
            emptyEdges,
            emptyEdges,
            emptyEdges,
            reachable ?? blocks.Select(block => block.Index).ToImmutableHashSet());
        return new ControlFlowStructuringState(new ValidatedControlFlowGraph(
            graph,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
    }

    // Ends continuations at the boundary unless a target lies past it, or always at the method's end when they run past it.
    private sealed class BoundaryContinuationExtentFinder(bool runsPast = false) : IContinuationExtentFinder
    {
        public int End(ControlFlowGraph graph, IReadOnlyCollection<int> targets, int start, int boundary, int methodEnd) =>
            runsPast || targets.Any(target => target > boundary) ? methodEnd : boundary;
    }

    // Records each call and ends continuations as BoundaryContinuationExtentFinder does.
    private sealed class RecordingContinuationExtentFinder : IContinuationExtentFinder
    {
        public List<(int[] Targets, int Start, int Boundary, int OuterEnd)> Calls { get; } = [];

        public int End(ControlFlowGraph graph, IReadOnlyCollection<int> targets, int start, int boundary, int methodEnd)
        {
            Calls.Add(([.. targets], start, boundary, methodEnd));
            return targets.Any(target => target > boundary) ? methodEnd : boundary;
        }
    }

    // Records, per continuation entry, the groups the state names by entry block while the continuation is structured.
    private sealed class EntryRecordingBlockRangeStructurer : IBlockRangeStructurer
    {
        public Dictionary<int, Dictionary<int, StructuredExceptionGroupDraft>> NamedGroups { get; } = [];

        public StructuredSequenceDraft Structure(ControlFlowStructuringState state, int offset, int length) =>
            StructuredSequenceDraft.Empty;

        public StructuredSequenceDraft Structure(ControlFlowStructuringState state, int entry, int start, int end)
        {
            NamedGroups[entry] = new Dictionary<int, StructuredExceptionGroupDraft>(state.ExceptionGroupsByEntry);
            return StructuredSequenceDraft.Empty;
        }
    }

    private sealed class RecordingLoopContinuationBuilder : ILoopContinuationBuilder
    {
        public List<int> Targets { get; } = [];

        public StructuredSequenceDraft Build(
            ControlFlowStructuringState state, int entry, int start, int end, LoopRegion loop)
        {
            Targets.Add(entry);
            return new StructuredSequenceDraft([new StructuredLoopBreakDraft()]);
        }
    }

    private sealed class UnusedLoopContinuationBuilder : ILoopContinuationBuilder
    {
        public StructuredSequenceDraft Build(
            ControlFlowStructuringState state,
            int entry,
            int start,
            int end,
            LoopRegion loop) => throw new InvalidOperationException();
    }

    private sealed class NonNestedFlowClassifier : INestedFlowClassifier
    {
        public IReadOnlySet<ExceptionGroupSource> Classify(
            ControlFlowStructuringState state,
            IReadOnlyList<NestedFlowGroup> groups) => new HashSet<ExceptionGroupSource>();
    }

    private sealed class EmptyBlockRangeStructurer : IBlockRangeStructurer
    {
        public List<int> Starts { get; } = [];

        public StructuredSequenceDraft Structure(
            ControlFlowStructuringState state,
            int offset,
            int length)
        {
            Starts.Add(offset);
            return StructuredSequenceDraft.Empty;
        }

        public StructuredSequenceDraft Structure(ControlFlowStructuringState state, int entry, int start, int end)
        {
            Starts.Add(entry);
            return StructuredSequenceDraft.Empty;
        }
    }

    private sealed class LeaveTargetsByTry(Dictionary<int, int[]> targets) : INormalLeaveTargetFinder
    {
        public int[] Find(
            ControlFlowStructuringState state,
            IEnumerable<CilExceptionRegion> regions,
            IReadOnlyCollection<ExceptionGroupSource> excluded,
            IReadOnlyCollection<ExceptionGroupSource> handlerExcluded) =>
            targets.GetValueOrDefault(regions.First().TryOffset, []);

        public int[] Find(
            ControlFlowStructuringState state,
            IEnumerable<CilExceptionRegion> regions,
            IReadOnlyCollection<NestedLeaveTargets> children) =>
            targets.GetValueOrDefault(regions.First().TryOffset, []);
    }

    private sealed class FixedNormalLeaveTargetFinder(int[] targets) :
        INormalLeaveTargetFinder
    {
        public int[] Find(
            ControlFlowStructuringState state,
            IEnumerable<CilExceptionRegion> regions,
            IReadOnlyCollection<ExceptionGroupSource> excluded,
            IReadOnlyCollection<ExceptionGroupSource> handlerExcluded) =>
            regions.First().TryOffset == 0 ? targets : [];

        public int[] Find(
            ControlFlowStructuringState state,
            IEnumerable<CilExceptionRegion> regions,
            IReadOnlyCollection<NestedLeaveTargets> children) =>
            regions.First().TryOffset == 0 ? targets : [];
    }
}
