// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Liveness;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines.StateMachineFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Liveness;

public sealed class FlowPredecessorFinderTests
{
    [Fact]
    public void EveryKindOfEdgeGivesAPredecessor()
    {
        var predecessors = new FlowPredecessorFinder(new Edges((0, 1)), new Edges((0, 2), (1, 2)), new Edges((2, 1)))
            .Find(Body((CilOperation.Nop, None), (CilOperation.Return, None)), new Dictionary<int, int>());

        Assert.Equal([[], [0, 2], [0, 1]], predecessors);
    }

    [Fact]
    public void ABodyIsRequired() => Assert.Throws<ArgumentNullException>("body", () =>
        new FlowPredecessorFinder(new Edges(), new Edges(), new Edges()).Find(null!, new Dictionary<int, int>()));

    private sealed class Edges(params (int, int)[] edges) : IFlowEdgeFinder
    {
        public IReadOnlyList<(int Source, int Target)> Find(CilMethodBody body, IReadOnlyDictionary<int, int> positions) => edges;
    }
}
