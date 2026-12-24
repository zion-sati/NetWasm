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

public sealed class FlowEdgeFinderTests
{
    private static IReadOnlyList<(int, int)> Edges(IFlowEdgeFinder finder, CilMethodBody body) =>
        finder.Find(body, Positions(body.Instructions));

    // Node 6 is where the finally's end goes, on to the leave's target. A target the body does not have is no edge.
    [Fact]
    public void AnInstructionGoesOnToItsTargetAndTheNext() =>
        Assert.Equal([(0, 1), (0, 5), (1, 5), (6, 5), (2, 6), (4, 5)], Edges(new InstructionEdgeFinder(), Body(
            (CilOperation.BranchIfTrue, To(5)), (CilOperation.Leave, To(5)), (CilOperation.EndFinally, None), (CilOperation.Branch, To(77)),
            (CilOperation.Pop, None), (CilOperation.Nop, None))));

    // The filter's own ends only, and a region whose offsets the body does not have has none.
    [Fact]
    public void AFiltersEndGoesToItsHandler() =>
        Assert.Equal([(1, 3), (2, 3)], Edges(new FilterEndEdgeFinder(), Body(Repeated(CilOperation.EndFilter, 4),
            Region(CilExceptionRegionKind.Finally, 0, 1, 1, 1), Region(CilExceptionRegionKind.Filter, 0, 1, 3, 1, filter: 1),
            Region(CilExceptionRegionKind.Filter, 0, 1, 3, 1, filter: 77), Region(CilExceptionRegionKind.Filter, 0, 1, 77, 1, filter: 1))));

    // An outer block [0, 3) with a filter, an inner one [1, 2) with two handlers, an empty one, and one whose handler the
    // body does not have.
    [Fact]
    public void AnInstructionGoesToTheHandlersOfTheBlocksThatHoldIt() =>
        Assert.Equal([(0, 5), (0, 4), (1, 5), (1, 4), (1, 3), (1, 6), (2, 5), (2, 4)], Edges(new ProtectedBlockEdgeFinder(),
            Body(Repeated(CilOperation.Nop, 7), Region(CilExceptionRegionKind.Finally, 1, 1, 3, 1), Region(CilExceptionRegionKind.Fault, 1, 1, 6, 1),
                Region(CilExceptionRegionKind.Filter, 0, 3, 5, 1, filter: 4), Region(CilExceptionRegionKind.Finally, 2, 0, 3, 1),
                Region(CilExceptionRegionKind.Finally, 0, 2, 77, 1))));

    private static ImmutableArray<CilInstruction> Repeated(CilOperation operation, int count) =>
        Body([.. Enumerable.Repeat((operation, (CilOperand?)null), count)]).Instructions;

    [Fact]
    public void ABodyAndPositionsAreRequired()
    {
        foreach (var finder in new IFlowEdgeFinder[] { new InstructionEdgeFinder(), new FilterEndEdgeFinder(), new ProtectedBlockEdgeFinder() })
        {
            Assert.Throws<ArgumentNullException>("body", () => finder.Find(null!, new Dictionary<int, int>()));
            Assert.Throws<ArgumentNullException>("positions", () => finder.Find(Body(), null!));
        }
    }
}
