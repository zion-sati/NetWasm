// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.GarbageCollection.Continuations;
using static NetWasm.Compiler.GarbageCollection.Tests.Continuations.ContinuationFixtures;

namespace NetWasm.Compiler.GarbageCollection.Tests.Continuations;

// Routes through the cleanups control leaves on its way.
public sealed class CleanupRouterTests
{
    private readonly CleanupRouter _router = new();

    // An inner finally (4..5) and an outer cleanup (6..7) around 0..1; 8 follows both.
    private static ManagedMethodBody Method(CilExceptionRegionKind outer = CilExceptionRegionKind.Finally) => Body(
        [I(0, CilOperation.Nop), I(1, CilOperation.Leave, 8), I(2, CilOperation.Nop), I(3, CilOperation.Leave, 8),
         I(4, CilOperation.Nop), I(5, CilOperation.EndFinally), I(6, CilOperation.Nop), I(7, CilOperation.EndFinally),
         I(8, CilOperation.Return)],
        [Cleanup(CilExceptionRegionKind.Finally, 0, 2, 4, 2), Cleanup(outer, 0, 6, 6, 2)]);

    private static ExceptionFlow FlowOf(ManagedMethodBody method) => Flow(method, new Dictionary<int, int[]>(),
        new Dictionary<int, int[]> { [0] = [0, 1], [1] = [0, 1] }, new Dictionary<int, int[]> { [0] = [4], [1] = [6] });

    [Fact]
    public void EachCleanupLeftLeadsToTheNextAndTheLastToTheTarget()
    {
        var method = Method();
        var flow = FlowOf(method);

        Assert.Equal([Reset(method, 4)], _router.Route(flow, 1, 8, exceptionalExit: false));

        Assert.Equal([6], Targets(method, flow.Normal[Block(method, 4)]));
        Assert.Equal([8], Targets(method, flow.Normal[Block(method, 6)]));
    }

    [Fact]
    public void ACleanupWhoseTryHoldsTheTargetIsNotLeft()
    {
        var method = Method();
        var flow = FlowOf(method);

        Assert.Equal([Reset(method, 4)], _router.Route(flow, 1, 2, exceptionalExit: false));

        Assert.Equal([2], Targets(method, flow.Normal[Block(method, 4)]));
        Assert.Empty(flow.Normal[Block(method, 6)]);
        Assert.Equal([Reset(method, 0)], _router.Route(flow, 1, 0, exceptionalExit: false));
    }

    [Fact]
    public void ALeaveBackBeforeTheTryRunsItsCleanup()
    {
        var method = Body([I(0, CilOperation.Nop), I(1, CilOperation.Nop), I(2, CilOperation.Nop), I(3, CilOperation.Leave, 0),
            I(4, CilOperation.Nop), I(5, CilOperation.EndFinally)], [Cleanup(CilExceptionRegionKind.Finally, 2, 2, 4, 2)]);
        var flow = Flow(method, new Dictionary<int, int[]>(), new Dictionary<int, int[]> { [3] = [0] },
            new Dictionary<int, int[]> { [0] = [4] });

        Assert.Equal([Reset(method, 4)], _router.Route(flow, 3, 0, exceptionalExit: false));

        Assert.Equal([0], Targets(method, flow.Normal[Block(method, 4)]));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFaultRunsOnlyOnAnExceptionalExit(bool exceptional)
    {
        var method = Method(CilExceptionRegionKind.Fault);
        var flow = FlowOf(method);

        Assert.Equal([Reset(method, 4)], _router.Route(flow, 0, 8, exceptional));

        Assert.Equal([exceptional ? 6 : 8], Targets(method, flow.Normal[Block(method, 4)]));
    }

    [Fact]
    public void WithNoTargetTheOutermostCleanupLeadsNowhere()
    {
        var method = Method();
        var flow = FlowOf(method);

        Assert.Equal([Reset(method, 4)], _router.Route(flow, 0, null, exceptionalExit: true));

        Assert.Equal([6], Targets(method, flow.Normal[Block(method, 4)]));
        Assert.Empty(flow.Normal[Block(method, 6)]);
    }

    [Fact]
    public void RejectsAMissingFlow() => Assert.Throws<ArgumentNullException>("flow", () => _router.Route(null!, 0, null, false));
}
