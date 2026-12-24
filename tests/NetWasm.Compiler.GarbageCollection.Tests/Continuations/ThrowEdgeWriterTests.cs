// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.GarbageCollection.Continuations;
using static NetWasm.Compiler.GarbageCollection.Tests.Continuations.ContinuationFixtures;

namespace NetWasm.Compiler.GarbageCollection.Tests.Continuations;

// The edges of a block that may throw, over fixed routes: 20 stands for the unwind out of the method, and each handler's
// route leads to the handler.
public sealed class ThrowEdgeWriterTests
{
    // A throwing block with a filter (2..5, two blocks) and handler 6, and a catch at 8, in that order around it, a
    // finally the search passes, and 12 after everything.
    private static readonly ManagedMethodBody Method = Body(
        [I(0, CilOperation.LoadNull), I(1, CilOperation.Throw),
         I(2, CilOperation.Pop), I(3, CilOperation.Branch, 4), Constant(4), I(5, CilOperation.EndFilter),
         I(6, CilOperation.Pop), I(7, CilOperation.Leave, 12),
         I(8, CilOperation.Pop), I(9, CilOperation.Leave, 12),
         I(10, CilOperation.Nop), I(11, CilOperation.EndFinally), I(12, CilOperation.Return)],
        [Filter(0, 2, 2, 6, 2), Catch(0, 2, 8, 2), Cleanup(CilExceptionRegionKind.Finally, 0, 10, 10, 2)]);

    private static readonly Dictionary<int, StackStorageFlowEdge> Handlers = new()
    {
        [-1] = Reset(Method, 10),
        [6] = Reset(Method, 6),
        [8] = Reset(Method, 8),
    };

    private static ExceptionFlow Write(FixedRouter router, int[] chain, params int[] throwing)
    {
        var flow = Flow(Method, new Dictionary<int, int[]> { [0] = chain },
            filterBlocks: new Dictionary<int, int[]> { [0] = [2, 4] }, throwing: throwing);
        new ThrowEdgeWriter(router).Write(flow, Method.ControlFlow.Graph.GetBlockAtOffset(0));
        return flow;
    }

    [Fact]
    public void WithoutAClauseTheExceptionUnwinds()
    {
        var router = new FixedRouter(Handlers);

        var flow = Write(router, [2]);

        Assert.Equal([10], Targets(Method, flow.Exceptional[Block(Method, 0)]));
        Assert.Equal([(0, (int?)null, true)], router.Routes);
    }

    [Fact]
    public void ACatchMayMatchOrNot()
    {
        var router = new FixedRouter(Handlers);

        var flow = Write(router, [1, 2]);

        Assert.Equal([8, 10], Targets(Method, flow.Exceptional[Block(Method, 0)]));
        Assert.Equal([(0, (int?)null, true), (0, 8, true)], router.Routes);
    }

    [Fact]
    public void AFilterRunsFirstAndItsEndAcceptsOrPassesTheExceptionOn()
    {
        var flow = Write(new FixedRouter(Handlers), [0, 1, 2]);

        Assert.Equal([2], Targets(Method, flow.Exceptional[Block(Method, 0)]));
        Assert.Equal([6, 8, 10], Targets(Method, flow.Normal[Block(Method, 4)]));
        Assert.Equal([4], Targets(Method, flow.Normal[Block(Method, 2)]));
        Assert.Empty(flow.Exceptional[Block(Method, 2)]);
        Assert.Empty(flow.Exceptional[Block(Method, 4)]);
    }

    [Fact]
    public void AFilterThatThrowsPassesTheExceptionOnAndNeverAccepts()
    {
        var flow = Write(new FixedRouter(Handlers), [0, 1], 2);

        Assert.Equal([8, 10], Targets(Method, flow.Exceptional[Block(Method, 2)]));
        Assert.Empty(flow.Exceptional[Block(Method, 4)]);
    }

    [Fact]
    public void RejectsWhatIsMissing()
    {
        var writer = new ThrowEdgeWriter(new FixedRouter([]));

        Assert.Throws<ArgumentNullException>("router", () => new ThrowEdgeWriter(null!));
        Assert.Throws<ArgumentNullException>("flow", () => writer.Write(null!, null!));
        Assert.Throws<ArgumentNullException>("block", () => writer.Write(Flow(Method, new Dictionary<int, int[]>()), null!));
    }
}
