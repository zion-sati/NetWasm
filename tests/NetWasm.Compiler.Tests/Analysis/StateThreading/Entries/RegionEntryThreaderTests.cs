// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.StateThreading.Entries;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading.Entries;

using static SequenceMachines;

public sealed class RegionEntryThreaderTests
{
    private static RegionEntryThreader Threader(int growth = 64) =>
        RegionEntryThreaderFactory.Create(Graphs, Stacks(), Dominance, OperandCalledMethodResolver.Instance, Quiet, growth);

    // The state is tested in the handlers alone, and every way out disposes what it did before, once.
    [Theory]
    [InlineData(false, false, -5)]
    [InlineData(false, true, -5)]
    [InlineData(true, false, -5)]
    [InlineData(true, false, 1)]
    [InlineData(true, false, 2)]
    [InlineData(true, true, 2)]
    [InlineData(false, false, 1)]
    public void ASequencesStateIsNotTestedAgain(bool consumerFinally, bool countsEveryFault, int consumerThrowsAt)
    {
        var body = Count(consumerFinally: consumerFinally, countsEveryFault: countsEveryFault, consumerThrowsAt: consumerThrowsAt);

        var threaded = Threader().Rewrite(body);

        AssertSame(body, threaded);
        var handlers = threaded.ExceptionRegions.Length;
        Assert.Equal(consumerFinally ? 3 : 2, handlers);
        Assert.Equal(handlers, Tests(threaded));
    }

    // The runs the tests compare differ in what they log, so one that skips or repeats a disposal shows.
    [Fact]
    public void EachWayOutLogsWhatItDisposed()
    {
        var body = Count(consumerFinally: true);
        var thrown = Count(consumerFinally: true, consumerThrowsAt: 2);

        Assert.Equal(10_103, IntegerCode.Run(body, 3, 1, -1));
        Assert.Equal(1_010_000, IntegerCode.Run(body, 3, 0, -1));
        Assert.Equal(1_010_100, IntegerCode.Run(body, 3, 1, 0));
        Assert.Equal(1_010_102, IntegerCode.Run(body, 3, 1, 2));
        Assert.Equal(1_010_101, IntegerCode.Run(thrown, 3, 1, -1));
    }

    // A finally runs when its block is left too, so it has one block to protect.
    [Fact]
    public void AFinallysBlockStaysWhole()
    {
        var body = Count(CilExceptionRegionKind.Finally);

        var threaded = Threader().Rewrite(body);

        AssertSame(body, threaded);
        Assert.Single(threaded.ExceptionRegions);
        Assert.Equal(Tests(body), Tests(threaded));
    }

    [Theory]
    [InlineData("bounds")]
    [InlineData("checks")]
    public void ABodyWithProofsStays(string proof)
    {
        var body = Count();
        body = proof == "bounds"
            ? body with { ArrayBoundsProof = new(body.Instructions, body.Locals, body.LocalSignatureTypes, []) }
            : body with { IntegerCheckProof = new(body.Instructions, [], []) };

        Assert.Same(body, Threader().Rewrite(body));
    }

    // Splits that settle nothing are dropped, eight at most, however many there are.
    [Theory]
    [InlineData(3, 3)]
    [InlineData(20, 8)]
    public void ASplitThatSettlesNothingIsDropped(int planned, int written)
    {
        var body = Count();
        var splits = new Splits(planned, body);
        var threader = new RegionEntryThreader(Graphs, splits, splits, new Unchanged());

        Assert.Same(body, threader.Rewrite(body));
        Assert.Equal(written, splits.Written);
    }

    [Fact]
    public void ABodyWithoutAFaultHandlerIsOnlyThreaded()
    {
        var splits = new Splits(1, Count());

        var body = Count(CilExceptionRegionKind.Finally);
        Assert.Same(body, new RegionEntryThreader(Graphs, splits, splits, new Unchanged()).Rewrite(body));
        Assert.Equal(0, splits.Planned);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var splits = new Splits(1, Count());
        Assert.Throws<ArgumentNullException>(() => new RegionEntryThreader(null!, splits, splits, new Unchanged()));
        Assert.Throws<ArgumentNullException>(() => new RegionEntryThreader(Graphs, null!, splits, new Unchanged()));
        Assert.Throws<ArgumentNullException>(() => new RegionEntryThreader(Graphs, splits, null!, new Unchanged()));
        Assert.Throws<ArgumentNullException>(() => new RegionEntryThreader(Graphs, splits, splits, null!));
        Assert.Throws<ArgumentNullException>(() => Threader().Rewrite(null!));
    }

    private sealed class Unchanged : IMethodRewriteRule
    {
        public CilMethodBody Rewrite(CilMethodBody body) => body;
    }

    // Plans the same split so many times, and writes the body anew for each.
    private sealed class Splits(int count, CilMethodBody body) : IRegionEntrySplitPlanner, IRegionSplitWriter
    {
        public int Planned { get; private set; }

        public int Written { get; private set; }

        public IEnumerable<RegionSplit> Plan(ControlFlowGraph graph)
        {
            Planned++;
            return Enumerable.Repeat(Planner().Plan(graph).First(), count);
        }

        public CilMethodBody Write(RegionSplit split)
        {
            Written++;
            return body with { };
        }
    }
}
