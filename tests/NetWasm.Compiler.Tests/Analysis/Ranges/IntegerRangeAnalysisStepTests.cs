// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Ranges.RangeFixture;

namespace NetWasm.Compiler.Tests.Analysis.Ranges;

public sealed class IntegerRangeAnalysisStepTests
{
    // A plan of one followed slot, the back edges given, blocks that leave the states scripted for them, and joins
    // that keep making new states until they are told to stop.
    private sealed class Steps : IRangeSlotPlanner, IBlockWalker, IRangeBlockOrderer, IRangeBlockRunner, IRangeStateJoiner
    {
        private BlockWalk? _walk;

        public bool Planned { get; init; } = true;
        public HashSet<(int From, int To)> Back { get; init; } = [];
        public ImmutableArray<int>? Places { get; init; }
        public Dictionary<int, int[]> Successors { get; init; } = [];
        public int NewStates { get; init; }
        public List<int> Ran { get; } = [];
        public List<string> Entries { get; } = [];
        public List<int> Roots { get; } = [];
        public List<RangeWidening> Widenings { get; } = [];

        public RangeSlotPlan? Plan(ControlFlowGraph graph) => Planned ? new(0, [R(0, 9)]) : null;

        public BlockWalk Walk(ControlFlowGraph graph, IEnumerable<int> roots)
        {
            Roots.AddRange(roots);
            return _walk = new([.. graph.Blocks.Select(static block => block.Index)], [], Back, []);
        }

        public ImmutableArray<int> Order(BlockWalk walk)
        {
            Assert.Same(_walk, walk);
            return Places ?? walk.Entered;
        }

        public IEnumerable<(int Successor, RangeState State)> Run(BasicBlock block, RangeState entry, RangeRunRequest request)
        {
            Ran.Add(block.Index);
            Entries.Add($"{block.Index}: {Show(entry.Slots)} | {Show(entry.Stack)}");
            request.Stacks[block.StartOffset] = [R(block.Index, block.Index)];
            return Successors.GetValueOrDefault(block.Index, []).Select(successor => (successor, new RangeState([R(1, 1)], [])));
        }

        public RangeState Join(RangeState previous, RangeState next, IntegerRange?[] bounds, ImmutableArray<CliValueKind> kinds,
            RangeWidening widening)
        {
            Widenings.Add(widening);
            return Widenings.Count <= NewStates ? new([R(Widenings.Count, Widenings.Count)], []) : previous;
        }
    }

    private static IntegerRangeAnalysis Analysis(Steps steps) => new(steps, steps, steps, steps, steps);

    private static readonly ValidatedControlFlowGraph Branches = Validated(Body([IntType], [],
        Code(CilOperation.LoadArgument, 0), Jump(CilOperation.BranchIfTrue, 3), Code(CilOperation.Return),
        Code(CilOperation.Return)));

    [Fact]
    public void LeavesAMethodWithoutAPlanAlone()
    {
        var steps = new Steps { Planned = false };

        Assert.Empty(Analysis(steps).StacksAt(Branches, new HashSet<int> { 0 }));
        Assert.Empty(steps.Ran);
    }

    [Fact]
    public void StartsAtTheEntryAndRunsEachBlockItsStateReaches()
    {
        var steps = new Steps { Successors = new() { [0] = [2, 1] } };

        var stacks = Analysis(steps).StacksAt(Branches, new HashSet<int>());

        Assert.Equal([0], steps.Roots);
        Assert.Equal([0, 1, 2], steps.Ran);
        Assert.Equal("0: [0,9] | ", steps.Entries[0]);
        Assert.Equal("1: [1,1] | ", steps.Entries[1]);
        Assert.Equal([0, 2, 3], stacks.Keys.Order());
        Assert.Empty(steps.Widenings);
    }

    // By their indices the last block would run after the one it leads to, which then ran again.
    [Fact]
    public void RunsTheBlocksInTheOrderGiven()
    {
        var steps = new Steps { Places = [0, 2, 1], Successors = new() { [0] = [1, 2], [2] = [1] }, NewStates = 1 };

        Analysis(steps).StacksAt(Branches, new HashSet<int>());

        Assert.Equal([0, 2, 1], steps.Ran);
    }

    [Fact]
    public void ABlockNothingReachesIsNotARoot()
    {
        var steps = new Steps();
        var skipping = Validated(Body([], [], Jump(CilOperation.Branch, 2), Code(CilOperation.Return), Code(CilOperation.Return)));

        Analysis(steps).StacksAt(skipping, new HashSet<int>());

        Assert.Equal([0], steps.Roots);
        Assert.Equal([0], steps.Ran);
    }

    [Fact]
    public void AHandlerStartsWithAnyValueOfItsTypesBesideTheEntry()
    {
        var steps = new Steps();
        var handled = Validated(Body([], [], false,
            [new(CilExceptionRegionKind.Finally, 0, 2, 2, 1, null, null)],
            Code(CilOperation.Nop), Jump(CilOperation.Leave, 3), Code(CilOperation.EndFinally), Code(CilOperation.Return)));

        Analysis(steps).StacksAt(handled, new HashSet<int>());

        Assert.Equal(steps.Roots, steps.Ran);
        Assert.Equal(2, steps.Ran.Count);
    }

    [Fact]
    public void AFilterAndItsHandlerStartTheirOwnWalks()
    {
        var steps = new Steps();
        var filtered = Validated(Body([], [], false,
            [new(CilExceptionRegionKind.Filter, 0, 2, 5, 2, null, 2)],
            Code(CilOperation.Nop), Jump(CilOperation.Leave, 7),
            Code(CilOperation.Pop), Code(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Code(CilOperation.EndFilter),
            Code(CilOperation.Pop), Jump(CilOperation.Leave, 7),
            Code(CilOperation.Return)));

        Analysis(steps).StacksAt(filtered, new HashSet<int>());

        Assert.Equal(3, steps.Ran.Count);
        Assert.Equal(2, steps.Entries.Count(entry => entry.EndsWith("?@-1", StringComparison.Ordinal)));
    }

    [Fact]
    public void ALoopWidensOnlyAtItsBackEdgeFirstToThresholdsThenToLimits()
    {
        var steps = new Steps { Successors = new() { [0] = [0] }, Back = [(0, 0)], NewStates = 8 };

        Analysis(steps).StacksAt(Branches, new HashSet<int>());

        // Two joins that change the entry, then four to other ranges' bounds, then to the limits.
        Assert.Equal(
            [RangeWidening.None, RangeWidening.None, RangeWidening.Thresholds, RangeWidening.Thresholds,
             RangeWidening.Thresholds, RangeWidening.Thresholds, RangeWidening.Limits, RangeWidening.Limits, RangeWidening.Limits],
            steps.Widenings);
        Assert.Equal(9, steps.Ran.Count);
    }

    [Fact]
    public void OtherEdgesNeverWiden()
    {
        var steps = new Steps { Successors = new() { [0] = [0] }, NewStates = 8 };

        Analysis(steps).StacksAt(Branches, new HashSet<int>());

        Assert.All(steps.Widenings, widening => Assert.Equal(RangeWidening.None, widening));
    }

    [Fact]
    public void RejectsMissingCollaboratorsAndArguments()
    {
        var s = new Steps();
        Assert.Throws<ArgumentNullException>(() => new IntegerRangeAnalysis(null!, s, s, s, s));
        Assert.Throws<ArgumentNullException>(() => new IntegerRangeAnalysis(s, null!, s, s, s));
        Assert.Throws<ArgumentNullException>(() => new IntegerRangeAnalysis(s, s, null!, s, s));
        Assert.Throws<ArgumentNullException>(() => new IntegerRangeAnalysis(s, s, s, null!, s));
        Assert.Throws<ArgumentNullException>(() => new IntegerRangeAnalysis(s, s, s, s, null!));
        Assert.Throws<ArgumentNullException>(() => Analysis(s).StacksAt(null!, new HashSet<int>()));
        Assert.Throws<ArgumentNullException>(() => Analysis(s).StacksAt(Branches, null!));
    }

    [Fact]
    public void TheFactoryComposesTheAnalysis()
    {
        var analysis = IntegerRangeAnalysisFactory.Create(new StackEffectResolver(new Calls()), NoDeclaredValueRanges.Instance);
        var graph = Validated(Body([], [], Code(CilOperation.LoadInt32, new CilOperand.ConstantI4(5)),
            Code(CilOperation.Pop), Code(CilOperation.Return)));

        Assert.Equal("[5,5]", Show(analysis.StacksAt(graph, new HashSet<int> { 1 })[1]));
    }

    private sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }
}
