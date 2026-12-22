// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.Continuations;
using static NetWasm.Compiler.GarbageCollection.Tests.Continuations.ContinuationFixtures;

namespace NetWasm.Compiler.GarbageCollection.Tests.Continuations;

// The edges of a block that ends in a leave.
public sealed class LeaveEdgeWriterTests
{
    [Fact]
    public void TheLeavesRouteReplacesTheBlocksEdges()
    {
        var method = Body([I(0, CilOperation.Nop), I(1, CilOperation.Leave, 4), I(2, CilOperation.Pop), I(3, CilOperation.Leave, 4),
            I(4, CilOperation.Return)], [Catch(0, 2, 2, 2)]);
        var flow = Flow(method, new Dictionary<int, int[]>());
        var router = new FixedRouter(new() { [4] = Reset(method, 2) });

        new LeaveEdgeWriter(router).Write(flow, method.ControlFlow.Graph.GetBlockAtOffset(0));

        Assert.Equal([Reset(method, 2)], flow.Normal[Block(method, 0)]);
        Assert.Equal([(1, (int?)4, false)], router.Routes);
    }

    [Fact]
    public void RejectsWhatIsMissing()
    {
        var method = Body([I(0, CilOperation.Return)]);
        var writer = new LeaveEdgeWriter(new FixedRouter([]));

        Assert.Throws<ArgumentNullException>("router", () => new LeaveEdgeWriter(null!));
        Assert.Throws<ArgumentNullException>("flow", () => writer.Write(null!, null!));
        Assert.Throws<ArgumentNullException>("block", () => writer.Write(Flow(method, new Dictionary<int, int[]>()), null!));
    }
}
