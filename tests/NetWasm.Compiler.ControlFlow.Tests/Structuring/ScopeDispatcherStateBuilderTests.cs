// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;
using Xunit;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

public sealed class ScopeDispatcherStateBuilderTests
{
    [Fact]
    public void EachDomainIsOneDispatcherAndNothingIsALoop()
    {
        var validated = ControlFlowStructuringStateTestFactory.Create().Validated!;
        var projected = validated.Graph with { };
        var method = ImmutableHashSet.Create(0, 11, 12);
        var handler = ImmutableHashSet.Create(21, 22);

        var state = Builder(new Projection(validated.Graph, projected),
            new Domains(projected, new(0, method), new(21, handler))).Build(validated);

        Assert.Same(validated, state.Validated);
        Assert.Same(projected, state.ContinuationGraph);
        Assert.True(state.DispatchesScopes);
        Assert.Empty(state.LoopsByHeader);
        Assert.Equal([0, 11, 12, 21, 22], state.DispatchersByNode.Keys.Order());
        Assert.All(method, block => Assert.Same(method, state.DispatchersByNode[block]));
        Assert.All(handler, block => Assert.Same(handler, state.DispatchersByNode[block]));
    }

    [Fact]
    public void ItRequiresItsCollaboratorsAndAMethod()
    {
        var graph = ControlFlowStructuringStateTestFactory.Create().Graph;
        var projection = new Projection(graph, graph);
        var domains = new Domains(graph);

        Assert.Throws<ArgumentNullException>(() => new ScopeDispatcherStateBuilder(null!, domains));
        Assert.Throws<ArgumentNullException>(() => new ScopeDispatcherStateBuilder(projection, null!));
        Assert.Throws<ArgumentNullException>(() => Builder(projection, domains).Build(null!));
    }

    private static ScopeDispatcherStateBuilder Builder(
        IExceptionContinuationGraphProjector projection, IControlFlowDomainFinder domains) =>
        new(projection, domains);

    private sealed class Projection(ControlFlowGraph original, ControlFlowGraph projected) : IExceptionContinuationGraphProjector
    {
        public ControlFlowGraph Project(ControlFlowGraph graph)
        {
            Assert.Same(original, graph);
            return projected;
        }
    }

    private sealed class Domains(ControlFlowGraph expected, params ControlFlowDomain[] domains) : IControlFlowDomainFinder
    {
        public ImmutableArray<ControlFlowDomain> Find(ControlFlowGraph graph)
        {
            Assert.Same(expected, graph);
            return [.. domains];
        }
    }
}
