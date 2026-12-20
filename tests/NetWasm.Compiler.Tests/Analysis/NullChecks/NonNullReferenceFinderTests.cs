// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.LoopLayouts;

namespace NetWasm.Compiler.Tests.Analysis.NullChecks;

// The planner's answer for a body: its graph built and its stack validated.
public sealed class NonNullReferenceFinderTests
{
    [Fact]
    public void PlansTheBodysValidatedGraph()
    {
        var body = Body([], Op(CilOperation.Nop), Op(CilOperation.Return));
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var stacks = new Stacks();
        var planner = new Planner(stacks);

        var found = new NonNullReferenceFinder(graphs, stacks, planner).Find(body);

        Assert.Equal([7], found);
        Assert.Same(body, stacks.Graph!.MethodBody);
    }

    [Fact]
    public void CollaboratorsAndBodyAreRequired()
    {
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var stacks = new Stacks();
        var planner = new Planner(stacks);

        Assert.Throws<ArgumentNullException>(() => new NonNullReferenceFinder(null!, stacks, planner));
        Assert.Throws<ArgumentNullException>(() => new NonNullReferenceFinder(graphs, null!, planner));
        Assert.Throws<ArgumentNullException>(() => new NonNullReferenceFinder(graphs, stacks, null!));
        Assert.Throws<ArgumentNullException>(() => new NonNullReferenceFinder(graphs, stacks, planner).Find(null!));
    }

    private sealed class Stacks : ITypedStackValidator
    {
        public ControlFlowGraph? Graph { get; private set; }

        public ValidatedControlFlowGraph? Validated { get; private set; }

        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph)
        {
            Graph = graph;
            Validated = new(graph, graph.Blocks.ToImmutableDictionary(block => block.Index, _ => ImmutableArray<CliValueKind>.Empty),
                graph.Blocks.SelectMany(block => block.Instructions).ToImmutableDictionary(instruction => instruction.Offset, _ => ImmutableArray<CliValueKind>.Empty));
            return Validated;
        }
    }

    private sealed class Planner(Stacks stacks) : IObjectNullCheckPlanner
    {
        public ImmutableHashSet<int> Plan(ValidatedControlFlowGraph controlFlow) =>
            ReferenceEquals(controlFlow, stacks.Validated) ? [7] : throw new InvalidOperationException();
    }
}
