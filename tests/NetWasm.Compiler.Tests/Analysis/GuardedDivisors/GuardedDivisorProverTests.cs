// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.GuardedDivisors;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.GuardedDivisors.GuardedFixtures;

namespace NetWasm.Compiler.Tests.Analysis.GuardedDivisors;

using Code = (CilOperation Operation, CilOperand? Operand);
using Slot = (bool Argument, int Index);

// The prover asks for the tree, its numbering, the slots' stores, the tests and then the checks, and stops before the checks
// when there is no test.
public sealed class GuardedDivisorProverTests
{
    private readonly RecordingDominance _dominance = new();
    private readonly Numberer _numberer = new();
    private readonly Stores _stores = new();
    private readonly Tests _tests = new();
    private readonly GuardedChecks _guardedChecks = new();

    [Fact]
    public void ReturnsWhatTheCheckFinderProvesOverTheActorsAnswers()
    {
        var graph = Graph(Guarded);
        HashSet<int> checks = [4, 5];

        var proven = Prover().Prove(Validated(graph), checks);

        Assert.Equal([4], proven);
        Assert.Same(graph, _dominance.Graph);
        Assert.Equal(0, _dominance.Entry);
        Assert.Equal(graph.ReachableBlocks, _dominance.Blocks);
        Assert.Same(graph, _numberer.Graph);
        Assert.Same(_dominance.Result, _numberer.Tree);
        Assert.Same(graph, _stores.Graph);
        Assert.Same(_numberer.Result.Enter, _stores.Enter);
        Assert.Same(graph, _tests.Graph);
        Assert.Same(_dominance.Result, _tests.Tree);
        Assert.Same(_numberer.Result, _tests.Numbering);
        Assert.Same(_stores.Result, _tests.Stores);
        Assert.Same(graph, _guardedChecks.Graph);
        Assert.Same(_numberer.Result, _guardedChecks.Numbering);
        Assert.Same(_tests.Result, _guardedChecks.Tests);
        Assert.Same(checks, _guardedChecks.Checks);
    }

    [Fact]
    public void WithoutATestTheChecksAreNotWalked()
    {
        _tests.Result = [];

        Assert.Empty(Prover().Prove(Validated(Graph(Guarded)), new HashSet<int> { 4 }));
        Assert.Equal(0, _guardedChecks.Calls);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var validated = Validated(Graph(Guarded));

        Assert.Throws<ArgumentNullException>(() => new GuardedDivisorProver(null!, _numberer, _stores, _tests, _guardedChecks));
        Assert.Throws<ArgumentNullException>(() => new GuardedDivisorProver(_dominance, null!, _stores, _tests, _guardedChecks));
        Assert.Throws<ArgumentNullException>(() => new GuardedDivisorProver(_dominance, _numberer, null!, _tests, _guardedChecks));
        Assert.Throws<ArgumentNullException>(() => new GuardedDivisorProver(_dominance, _numberer, _stores, null!, _guardedChecks));
        Assert.Throws<ArgumentNullException>(() => new GuardedDivisorProver(_dominance, _numberer, _stores, _tests, null!));
        Assert.Throws<ArgumentNullException>(() => Prover().Prove(null!, new HashSet<int>()));
        Assert.Throws<ArgumentNullException>(() => Prover().Prove(validated, null!));
    }

    private GuardedDivisorProver Prover() => new(_dominance, _numberer, _stores, _tests, _guardedChecks);

    private sealed class RecordingDominance : IControlFlowDominanceAnalyzer
    {
        public DominatorTree? Result { get; private set; }

        public ControlFlowGraph? Graph { get; private set; }

        public int Entry { get; private set; }

        public ImmutableHashSet<int>? Blocks { get; private set; }

        public DominatorTree Analyze(ControlFlowGraph graph, int entry, ImmutableHashSet<int> blocks)
        {
            (Graph, Entry, Blocks) = (graph, entry, blocks);
            return Result = Dominance().Analyze(graph, entry, blocks);
        }
    }

    private sealed class Numberer : IDominatorTreeNumberer
    {
        public DominatorNumbering Result { get; private set; } = null!;

        public ControlFlowGraph? Graph { get; private set; }

        public DominatorTree? Tree { get; private set; }

        public DominatorNumbering Number(ControlFlowGraph graph, DominatorTree tree)
        {
            (Graph, Tree) = (graph, tree);
            return Result = new DominatorTreeNumberer().Number(graph, tree);
        }
    }

    private sealed class Stores : ISlotStoreFinder
    {
        public Dictionary<Slot, List<int>?> Result { get; } = [];

        public ControlFlowGraph? Graph { get; private set; }

        public IReadOnlyDictionary<int, int>? Enter { get; private set; }

        public Dictionary<Slot, List<int>?> Find(ControlFlowGraph graph, IReadOnlyDictionary<int, int> enter)
        {
            (Graph, Enter) = (graph, enter);
            return Result;
        }
    }

    private sealed class Tests : IGuardTestFinder
    {
        public Dictionary<int, Slot> Result { get; set; } = new() { [1] = (true, 0) };

        public ControlFlowGraph? Graph { get; private set; }

        public DominatorTree? Tree { get; private set; }

        public DominatorNumbering? Numbering { get; private set; }

        public Dictionary<Slot, List<int>?>? Stores { get; private set; }

        public Dictionary<int, Slot> Find(
            ControlFlowGraph graph, DominatorTree tree, DominatorNumbering numbering, Dictionary<Slot, List<int>?> stores)
        {
            (Graph, Tree, Numbering, Stores) = (graph, tree, numbering, stores);
            return Result;
        }
    }

    private sealed class GuardedChecks : IGuardedCheckFinder
    {
        public int Calls { get; private set; }

        public ControlFlowGraph? Graph { get; private set; }

        public DominatorNumbering? Numbering { get; private set; }

        public Dictionary<int, Slot>? Tests { get; private set; }

        public IReadOnlySet<int>? Checks { get; private set; }

        public ImmutableHashSet<int> Find(
            ControlFlowGraph graph, DominatorNumbering numbering, Dictionary<int, Slot> tests, IReadOnlySet<int> checks)
        {
            Calls++;
            (Graph, Numbering, Tests, Checks) = (graph, numbering, tests, checks);
            return [4];
        }
    }
}
