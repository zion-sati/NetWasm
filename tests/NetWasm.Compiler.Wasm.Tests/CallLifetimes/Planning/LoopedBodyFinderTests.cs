// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.CallLifetimes;
using NetWasm.Compiler.Wasm.Emission.CallLifetimes.Planning;
using static NetWasm.Compiler.Wasm.Tests.CallLifetimes.Planning.PlanningFixtures;

namespace NetWasm.Compiler.Wasm.Tests.CallLifetimes.Planning;

// The body's flow graph, built as it is without exception regions, and the blocks of it in a natural loop.
public sealed class LoopedBodyFinderTests
{
    private readonly Graphs _graphs = new(LoopGraph());
    private readonly Loops _loops = new();

    [Fact]
    public void BuildsTheGraphFromTheHeadersPartsAndReturnsTheUnionOfTheLoops()
    {
        var header = LoopHeader(CliValueKind.F8);
        _loops.Result = [ImmutableHashSet.Create(1), ImmutableHashSet.Create(1, 2)];

        var body = new LoopedBodyFinder(_graphs, _loops).Find(header);

        Assert.NotNull(body);
        Assert.Same(_graphs.Graph, body.Graph);
        Assert.Equal([1, 2], body.Blocks.Order().ToArray());
        Assert.Same(header.Method, _graphs.Observed!.Method);
        Assert.Equal(header.MaxStack, _graphs.Observed.MaxStack);
        Assert.Equal(header.Locals, _graphs.Observed.Locals);
        Assert.Equal(header.Instructions, _graphs.Observed.Instructions);
        Assert.Equal(header.LocalSignatureTypes, _graphs.Observed.LocalSignatureTypes);
        Assert.Equal(header.MethodInstance, _graphs.Observed.MethodInstance);
    }

    [Fact]
    public void AnalyzesFromTheEntryOverTheReachableBlocks()
    {
        new LoopedBodyFinder(_graphs, _loops).Find(LoopHeader(CliValueKind.F8));

        Assert.Equal(0, _loops.Entry);
        Assert.Equal([0, 1, 2], _loops.Blocks!.Order().ToArray());
        Assert.Equal(1, _loops.Calls);
    }

    [Fact]
    public void ABodyWithoutALoopHasNoLoopedBody()
    {
        _loops.Result = [];

        Assert.Null(new LoopedBodyFinder(_graphs, _loops).Find(LoopHeader(CliValueKind.F8)));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        Assert.Throws<ArgumentNullException>(() => new LoopedBodyFinder(null!, _loops));
        Assert.Throws<ArgumentNullException>(() => new LoopedBodyFinder(_graphs, null!));
        Assert.Throws<ArgumentNullException>(() => new LoopedBodyFinder(_graphs, _loops).Find(null!));
    }

    private sealed class Graphs(ControlFlowGraph graph) : IControlFlowGraphBuilder
    {
        public ControlFlowGraph Graph { get; } = graph;

        public CilMethodBody? Observed { get; private set; }

        public ControlFlowGraph Build(CilMethodBody body)
        {
            Observed = body;
            return Graph;
        }
    }

    private sealed class Loops : IControlFlowNaturalLoopAnalyzer
    {
        public ImmutableArray<ImmutableHashSet<int>> Result { get; set; } = [ImmutableHashSet.Create(1)];

        public int Calls { get; private set; }

        public int Entry { get; private set; }

        public ImmutableHashSet<int>? Blocks { get; private set; }

        public ImmutableArray<ImmutableHashSet<int>> Analyze(ControlFlowGraph graph, int entry, ImmutableHashSet<int> blocks)
        {
            Calls++;
            Entry = entry;
            Blocks = blocks;
            return Result;
        }
    }
}
