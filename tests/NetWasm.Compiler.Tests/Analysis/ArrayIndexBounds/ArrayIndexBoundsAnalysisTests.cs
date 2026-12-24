// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ArrayIndexBounds.ArrayIndexBoundsFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ArrayIndexBounds;

// The analysis asks for the guards of the reached blocks, solves them where there are any and projects the solution
// onto the asked instructions.
public sealed class ArrayIndexBoundsAnalysisTests
{
    // 0 br 2; 1 nop (never reached); 2 ret
    private readonly ValidatedControlFlowGraph _flow = Flow([Op(CilOperation.Branch, Tgt(2)), Op(CilOperation.Nop), Op(CilOperation.Return)]);

    private readonly Guards _guards = new(new Dictionary<int, ArrayIndexGuard>());
    private readonly Solver _solver = new();
    private readonly Projector _projector = new();

    [Fact]
    public void AsksForNothingWhenNoInstructionIsAskedAbout()
    {
        Assert.Empty(Analysis().BoundsAt(_flow, new HashSet<int>()));

        Assert.Equal(0, _guards.Calls);
        Assert.Equal(0, _solver.Calls);
        Assert.Equal(0, _projector.Calls);
    }

    [Fact]
    public void FindsTheGuardsOnlyOfTheReachedBlocks()
    {
        Analysis().BoundsAt(_flow, new HashSet<int> { 0 });

        Assert.Equal([BlockAt(_flow, 0), BlockAt(_flow, 2)], _guards.Reached);
    }

    [Fact]
    public void WithNoGuardItSolvesNothingAndProjectsAnEmptySolution()
    {
        var offsets = new HashSet<int> { 0 };

        var bounds = Analysis().BoundsAt(_flow, offsets);

        Assert.Equal(0, _solver.Calls);
        Assert.Empty(_projector.Entries!);
        Assert.Same(offsets, _projector.Offsets);
        Assert.Same(_projector.Result, bounds);
    }

    [Fact]
    public void WithGuardsItSolvesThemAndProjectsTheSolution()
    {
        var guard = new ArrayIndexGuard(BlockAt(_flow, 2), ArgumentBound);
        var guards = new Guards(new Dictionary<int, ArrayIndexGuard> { [BlockAt(_flow, 0)] = guard });
        var offsets = new HashSet<int> { 0 };

        var bounds = new ArrayIndexBoundsAnalysis(guards, _solver, _projector).BoundsAt(_flow, offsets);

        Assert.Same(_flow.Graph, _solver.Graph);
        Assert.Equal(guard, _solver.Guards![BlockAt(_flow, 0)]);
        Assert.Same(_solver.Solution, _projector.Entries);
        Assert.Equal([BlockAt(_flow, 0), BlockAt(_flow, 2)], _projector.Reached);
        Assert.Same(_projector.Result, bounds);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        Assert.Throws<ArgumentNullException>(() => new ArrayIndexBoundsAnalysis(null!, _solver, _projector));
        Assert.Throws<ArgumentNullException>(() => new ArrayIndexBoundsAnalysis(_guards, null!, _projector));
        Assert.Throws<ArgumentNullException>(() => new ArrayIndexBoundsAnalysis(_guards, _solver, null!));
        Assert.Throws<ArgumentNullException>(() => Analysis().BoundsAt(null!, new HashSet<int>()));
        Assert.Throws<ArgumentNullException>(() => Analysis().BoundsAt(_flow, null!));
    }

    private ArrayIndexBoundsAnalysis Analysis() => new(_guards, _solver, _projector);

    private sealed class Guards(IReadOnlyDictionary<int, ArrayIndexGuard> found) : IArrayIndexGuardFinder
    {
        public int Calls { get; private set; }

        public int[] Reached { get; private set; } = [];

        public IReadOnlyDictionary<int, ArrayIndexGuard> Find(ValidatedControlFlowGraph controlFlow, IReadOnlyList<BasicBlock> reached)
        {
            Calls++;
            Reached = [.. reached.Select(block => block.Index)];
            return found;
        }
    }

    private sealed class Solver : IArrayIndexBoundSolver
    {
        public int Calls { get; private set; }

        public ControlFlowGraph? Graph { get; private set; }

        public IReadOnlyDictionary<int, ArrayIndexGuard>? Guards { get; private set; }

        public IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> Solution { get; } =
            new Dictionary<int, ImmutableHashSet<ArrayIndexBound>> { [0] = Bounds(ArgumentBound) };

        public IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> Solve(
            ControlFlowGraph graph, IReadOnlyDictionary<int, ArrayIndexGuard> guards)
        {
            Calls++;
            Graph = graph;
            Guards = guards;
            return Solution;
        }
    }

    private sealed class Projector : IArrayIndexBoundProjector
    {
        public int Calls { get; private set; }

        public int[] Reached { get; private set; } = [];

        public IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>>? Entries { get; private set; }

        public IReadOnlySet<int>? Offsets { get; private set; }

        public IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> Result { get; } =
            new Dictionary<int, ImmutableHashSet<ArrayIndexBound>> { [0] = Bounds() };

        public IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> Project(
            IReadOnlyList<BasicBlock> reached,
            IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> entries,
            IReadOnlySet<int> offsets)
        {
            Calls++;
            Reached = [.. reached.Select(block => block.Index)];
            Entries = entries;
            Offsets = offsets;
            return Result;
        }
    }
}
