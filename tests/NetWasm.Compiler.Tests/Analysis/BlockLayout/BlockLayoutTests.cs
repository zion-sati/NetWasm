// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.BlockLayout;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.BlockLayout;

using static Fusion.ShownBodies;

public sealed class BlockLayoutTests
{
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private static readonly BlockOrderPlanner Orders =
        new(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()), new LoopNestForestBuilder());
    private static readonly RegionBlockOrderPlanner Planner = new(Orders, new RegionTreeReader());
    private static readonly OrderedBlockWriter Writer = new(new BranchInverter());

    private static CilMethodBody Body(IntegerCode code) => code.Body([CliValueKind.I4, CliValueKind.I4]) with { InitializesLocals = true };

    // The body laid out, valid still, and with the same results.
    private static string LaidOut(IntegerCode code)
    {
        var body = Body(code);
        IntegerCode.Validate(body);
        var laid = new BlockLayoutRewriter(Graphs, Planner, Writer).Rewrite(body);
        IntegerCode.Validate(laid);
        for (var a = -1; a < 5; a++)
        {
            for (var b = -1; b < 5; b++) Assert.Equal(IntegerCode.Run(body, a, b, 3), IntegerCode.Run(laid, a, b, 3));
        }
        return Show(laid);
    }

    // s += i
    private static IntegerCode Sum(IntegerCode code) => code.Load(1).Load(0).Op(CilOperation.Add).Store(1);

    // i++
    private static IntegerCode Step(IntegerCode code) => code.Load(0).Ld(1).Op(CilOperation.Add).Store(0);

    private const string SumAndStep = "LoadLocal:1 LoadLocal:0 Add StoreLocal:1 LoadLocal:0 LoadInt32 Add StoreLocal:0";

    // The pieces of `for (; i < a; i++) s += i;` as inlining leaves them.
    [Fact]
    public void ALoopInPiecesBecomesOneRunWithItsTestAtTheEnd()
    {
        var code = new IntegerCode().Go(CilOperation.Branch, "test");
        Step(code.Label("step")).Go(CilOperation.Branch, "test");
        code.Label("out").Load(1).Op(CilOperation.Return);
        Sum(code.Label("body").Op(CilOperation.Nop)).Go(CilOperation.Branch, "step");
        code.Label("test").Op(CilOperation.Nop).Load(0).Arg(0).Go(CilOperation.BranchIfLessThanSigned, "body").Go(CilOperation.Branch, "out");

        Assert.Equal($"Branch->9 {SumAndStep} LoadLocal:0 LoadArgument:0 BranchIfLessThanSigned->1 LoadLocal:1 Return", LaidOut(code));
    }

    // `while (true) { if (i >= a) break; ... }`: a branch that a NaN takes neither way can't be turned around.
    [Fact]
    public void ATestThatLeavesByAnOrderedComparisonGoesLastToo()
    {
        var code = new IntegerCode().Ld(0).Store(1).Label("test").Load(0).Arg(0).Go(CilOperation.BranchIfGreaterThanOrEqualSigned, "out");
        Step(Sum(code)).Go(CilOperation.Branch, "test").Label("out").Load(1).Op(CilOperation.Return);

        Assert.Equal($"LoadInt32 StoreLocal:1 Branch->11 {SumAndStep} " +
            "LoadLocal:0 LoadArgument:0 BranchIfGreaterThanOrEqualSigned->15 Branch->3 LoadLocal:1 Return", LaidOut(code));
    }

    [Theory]
    [InlineData(CilOperation.BranchIfEqual, CilOperation.BranchIfNotEqual)]
    [InlineData(CilOperation.BranchIfNotEqual, CilOperation.BranchIfEqual)]
    public void ATestThatLeavesOnEqualityIsTurnedAround(CilOperation leaves, CilOperation stays)
    {
        var code = new IntegerCode().Ld(0).Store(1).Label("test").Load(0).Arg(0).Go(leaves, "out");
        Step(Sum(code)).Go(CilOperation.Branch, "test").Label("out").Load(1).Op(CilOperation.Return);

        // Run only where the loop ends: the result's shape is the same for both.
        var laid = Show(new BlockLayoutRewriter(Graphs, Planner, Writer).Rewrite(Body(code)));
        Assert.Equal($"LoadInt32 StoreLocal:1 Branch->11 {SumAndStep} LoadLocal:0 LoadArgument:0 {stays}->3 LoadLocal:1 Return", laid);
    }

    [Theory]
    [InlineData(CilOperation.BranchIfTrue, CilOperation.BranchIfFalse)]
    [InlineData(CilOperation.BranchIfFalse, CilOperation.BranchIfTrue)]
    public void ABranchOverTheBlockThatFollowsIsTurnedAround(CilOperation branch, CilOperation inverted)
    {
        // The arm that falls through jumps to code placed first, so the arm branched to follows.
        var body = Body(new IntegerCode().Arg(0).Go(branch, "taken").Go(CilOperation.Branch, "other")
            .Label("taken").Ld(1).Op(CilOperation.Return).Label("other").Ld(2).Op(CilOperation.Return));
        var graph = Graphs.Build(body);

        Assert.Equal($"LoadArgument:0 {inverted}->4 LoadInt32 Return LoadInt32 Return",
            Show(Writer.Write(graph, [0, 2, 1, 3])));
    }

    [Fact]
    public void TheCodeAfterABranchComesBeforeTheCodeItGoesTo()
    {
        var code = new IntegerCode().Arg(0).Go(CilOperation.BranchIfTrue, "one").Go(CilOperation.Branch, "two")
            .Label("one").Ld(1).Store(0).Go(CilOperation.Branch, "end").Label("two").Ld(2).Store(0).Go(CilOperation.Branch, "end")
            .Label("end").Load(0).Op(CilOperation.Return);

        Assert.Equal("LoadArgument:0 BranchIfTrue->5 LoadInt32 StoreLocal:0 Branch->7 LoadInt32 StoreLocal:0 LoadLocal:0 Return", LaidOut(code));
    }

    // do { ... } while (i < a), and a loop with a second exit at its end: the test is where it belongs.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALoopThatTestsAtItsEndKeepsItsOrder(bool alsoAtTop)
    {
        var code = new IntegerCode().Ld(0).Store(1).Label("top");
        if (alsoAtTop) code.Load(0).Arg(1).Go(CilOperation.BranchIfEqual, "out");
        Step(Sum(code)).Load(0).Arg(0).Go(CilOperation.BranchIfLessThanSigned, "top").Label("out").Load(1).Op(CilOperation.Return);

        Assert.Equal(Show(Body(code)), LaidOut(code));
    }

    // A `continue` goes back to the test too, and stays in the loop otherwise.
    [Fact]
    public void ALoopWithAContinueHasItsTestAtTheEnd()
    {
        var code = Step(new IntegerCode().Ld(-1).Store(0).Label("test").Load(0).Arg(0).Go(CilOperation.BranchIfEqual, "out"))
            .Load(0).Go(CilOperation.BranchIfFalse, "test");
        Sum(code).Go(CilOperation.Branch, "test").Label("out").Load(1).Op(CilOperation.Return);

        Assert.StartsWith("LoadInt32 StoreLocal:0 Branch->", Show(new BlockLayoutRewriter(Graphs, Planner, Writer).Rewrite(Body(code))));
    }

    [Fact]
    public void AMethodStillStartsAtItsFirstInstruction()
    {
        var code = new IntegerCode().Label("test").Load(0).Arg(0).Go(CilOperation.BranchIfGreaterThanOrEqualSigned, "out");
        Step(Sum(code)).Go(CilOperation.Branch, "test").Label("out").Load(1).Op(CilOperation.Return);

        Assert.Equal(Show(Body(code)), LaidOut(code));
    }

    // The inner loop's pieces come after the method's end, and still land inside the outer loop.
    [Fact]
    public void ALoopInsideALoopStaysInsideIt()
    {
        var code = new IntegerCode().Go(CilOperation.Branch, "outer")
            .Label("out").Load(1).Op(CilOperation.Return)
            .Label("outer").Load(0).Arg(0).Go(CilOperation.BranchIfLessThanSigned, "start").Go(CilOperation.Branch, "out")
            .Label("next");
        Step(code).Go(CilOperation.Branch, "outer").Label("start").Go(CilOperation.Branch, "inner").Label("work");
        Sum(code).Load(1).Ld(1).Op(CilOperation.Add).Store(1).Go(CilOperation.Branch, "inner")
            .Label("inner").Load(1).Arg(1).Go(CilOperation.BranchIfLessThanSigned, "work").Go(CilOperation.Branch, "next");

        Assert.Equal("Branch->17 Branch->10 LoadLocal:1 LoadLocal:0 Add StoreLocal:1 LoadLocal:1 LoadInt32 Add StoreLocal:1 " +
            "LoadLocal:1 LoadArgument:1 BranchIfLessThanSigned->2 LoadLocal:0 LoadInt32 Add StoreLocal:0 " +
            "LoadLocal:0 LoadArgument:0 BranchIfLessThanSigned->1 LoadLocal:1 Return", LaidOut(code));
    }

    [Fact]
    public void CodeNothingReachesGoes() =>
        Assert.Equal("LoadInt32 Return", LaidOut(new IntegerCode().Go(CilOperation.Branch, "end").Ld(1).Op(CilOperation.Return)
            .Label("end").Ld(2).Op(CilOperation.Return)));

    private static CilExceptionRegion Region(CilExceptionRegionKind kind, IntegerCode code, string start, string handler, string? end) =>
        new(kind, code[start], code[handler] - code[start], code[handler], (end is null ? code.Count : code[end]) - code[handler], null, null);

    // The loop beside a protected block is put in order, and the block with its handlers, in order itself, stays in one piece
    // after the code it is entered from, wherever the plan has its pieces.
    [Fact]
    public void AProtectedBlockStaysInOnePiece()
    {
        var code = new IntegerCode().Go(CilOperation.Branch, "before");
        Step(code.Label("step")).Go(CilOperation.Branch, "test");
        code.Label("out").Load(1).Op(CilOperation.Return);
        code.Label("before").Op(CilOperation.Nop).Label("try").Go(CilOperation.Branch, "last")
            .Label("first").Ld(5).Store(1).Go(CilOperation.Leave, "test").Label("last").Go(CilOperation.Branch, "first")
            .Label("finally").Ld(1).Store(0).Op(CilOperation.EndFinally);
        Sum(code.Label("body")).Go(CilOperation.Branch, "step");
        code.Label("test").Load(0).Arg(0).Go(CilOperation.BranchIfLessThanSigned, "body").Go(CilOperation.Branch, "out");
        var body = code.Body([CliValueKind.I4, CliValueKind.I4], static code => [Region(CilExceptionRegionKind.Finally, code, "try", "finally", "body")]) with
        {
            InitializesLocals = true,
        };
        IntegerCode.Validate(body);

        var laid = new BlockLayoutRewriter(Graphs, Planner, Writer).Rewrite(body);

        IntegerCode.Validate(laid);
        Assert.Equal("Nop Nop Nop Nop LoadInt32 StoreLocal:1 Leave->18 LoadInt32 StoreLocal:0 EndFinally " +
            $"{SumAndStep} LoadLocal:0 LoadArgument:0 BranchIfLessThanSigned->10 Nop LoadLocal:1 Return", Show(laid));
        Assert.Equal([new(CilExceptionRegionKind.Finally, 2, 5, 7, 3, null, null)], laid.ExceptionRegions);
    }

    // The outermost regions, each with the block before it and its handler, and in its parts the regions inside it.
    [Fact]
    public void EachRegionIsAPieceOfWhatItIsIn()
    {
        var body = new IntegerCode().Op(CilOperation.Nop)
            .Label("outer").Op(CilOperation.Nop).Label("inner").Go(CilOperation.Leave, "after")
            .Label("inner fault").Op(CilOperation.EndFinally).Label("after").Go(CilOperation.Leave, "next")
            .Label("outer finally").Op(CilOperation.EndFinally)
            .Label("next").Op(CilOperation.Nop).Label("beside").Go(CilOperation.Leave, "apart")
            .Label("beside finally").Op(CilOperation.EndFinally)
            .Label("apart").Arg(0).Go(CilOperation.BranchIfTrue, "far").Label("far").Op(CilOperation.Nop)
            .Label("last").Go(CilOperation.Leave, "end").Label("end").Ld(1).Op(CilOperation.Return)
            .Label("last finally").Op(CilOperation.EndFinally)
            .Body(regions: static code =>
            [
                Region(CilExceptionRegionKind.Fault, code, "inner", "inner fault", "after"),
                Region(CilExceptionRegionKind.Finally, code, "outer", "outer finally", "next"),
                Region(CilExceptionRegionKind.Finally, code, "beside", "beside finally", "apart"),
                Region(CilExceptionRegionKind.Finally, code, "last", "last finally", null) with { TryLength = 1 },
            ]);
        var graph = Graphs.Build(body);

        Assert.Equal("0-13{0-5(1-4{1-3(2-2 3-3)} 5-5) 6-8(7-7 8-8) 10-13(11-11 13-13)}", Tree(new RegionTreeReader().Read(graph)));
    }

    // Two handlers of one protected block, which has a region of its own, and a filter with its handler.
    [Fact]
    public void ARegionsPartsAreItsProtectedBlockFiltersAndHandlers()
    {
        EntityKey caught = new(new AssemblyIdentity("fixture"), 0x02000001);
        var body = new IntegerCode().Op(CilOperation.Nop)
            .Label("try").Go(CilOperation.Leave, "end")
            .Label("fault").Op(CilOperation.EndFinally).Label("rest").Go(CilOperation.Leave, "end")
            .Label("catch").Op(CilOperation.Pop).Go(CilOperation.Leave, "end")
            .Label("filter").Op(CilOperation.Pop).Ld(1).Op(CilOperation.EndFilter)
            .Label("handler").Op(CilOperation.Pop).Go(CilOperation.Leave, "end")
            .Label("end").Ld(1).Op(CilOperation.Return)
            .Body(regions: code =>
            [
                Region(CilExceptionRegionKind.Fault, code, "try", "fault", "rest"),
                Region(CilExceptionRegionKind.Catch, code, "try", "catch", "filter") with { CatchType = caught },
                Region(CilExceptionRegionKind.Filter, code, "try", "handler", "end") with
                {
                    TryLength = code["catch"] - code["try"],
                    FilterOffset = code["filter"],
                },
            ]);

        Assert.Equal("0-7{0-6(1-3{1-2(1-1 2-2)} 4-4 5-5 6-6)}", Tree(new RegionTreeReader().Read(Graphs.Build(body))));
    }

    // No block is between them, so one span has both, and each part still has its own.
    [Fact]
    public void ARegionRightAfterAnotherIsInTheSameSpan()
    {
        var body = new IntegerCode().Op(CilOperation.Nop)
            .Label("first").Go(CilOperation.Leave, "end").Label("first finally").Op(CilOperation.EndFinally)
            .Label("second").Op(CilOperation.Nop).Label("inner").Go(CilOperation.Leave, "rest").Label("inner fault").Op(CilOperation.EndFinally)
            .Label("rest").Go(CilOperation.Leave, "end").Label("second finally").Op(CilOperation.EndFinally)
            .Label("end").Ld(1).Op(CilOperation.Return)
            .Body(regions: static code =>
            [
                Region(CilExceptionRegionKind.Fault, code, "inner", "inner fault", "rest"),
                Region(CilExceptionRegionKind.Finally, code, "second", "second finally", "end"),
                Region(CilExceptionRegionKind.Finally, code, "first", "first finally", "second"),
            ]);

        Assert.Equal("0-8{0-7(1-1 2-2 3-6{3-5(4-4 5-5)} 7-7)}", Tree(new RegionTreeReader().Read(Graphs.Build(body))));
    }

    // Generated code has as many, in any order: each is found with its own parts and those inside it.
    [Fact]
    public void ThousandsOfRegionsSideBySideEachHoldTheirOwn()
    {
        const int Count = 3000;
        var code = new IntegerCode();
        for (var index = 0; index < Count; index++)
        {
            code = code.Label($"before {index}").Op(CilOperation.Nop).Label($"try {index}").Op(CilOperation.Nop)
                .Label($"inner {index}").Go(CilOperation.Leave, $"rest {index}").Label($"inner fault {index}").Op(CilOperation.EndFinally)
                .Label($"rest {index}").Go(CilOperation.Leave, $"before {index + 1}").Label($"finally {index}").Op(CilOperation.EndFinally);
        }
        var body = code.Label($"before {Count}").Ld(1).Op(CilOperation.Return).Body(regions: code =>
        [
            .. Enumerable.Range(0, Count).Reverse().Select(index =>
                Region(CilExceptionRegionKind.Finally, code, $"try {index}", $"finally {index}", $"before {index + 1}")),
            .. Enumerable.Range(0, Count).Select(index =>
                Region(CilExceptionRegionKind.Fault, code, $"inner {index}", $"inner fault {index}", $"rest {index}")),
        ]);

        var regions = new RegionTreeReader().Read(Graphs.Build(body)).Regions;

        Assert.Equal(Count, regions.Sum(static region => region.Parts.Count(static part => !part.Regions.IsEmpty)));
        Assert.Equal(2 * Count, regions.Sum(static region => region.Parts.Length));
        Assert.All(regions.SelectMany(static region => region.Parts).Where(static part => !part.Regions.IsEmpty), static part =>
        {
            var inner = Assert.Single(part.Regions);
            Assert.Equal(2, inner.Parts.Length);
            Assert.All(inner.Parts, inside => Assert.InRange(inside.First, part.First, part.Last));
        });
    }

    // A browser compiles on the engine's stack: a call per level overflows this thread and fails the test run loudly.
    [Fact]
    public void RegionsNestedHundredsDeepAreOrderedOnASmallStack()
    {
        const int Depth = 600;
        var code = new IntegerCode().Op(CilOperation.Nop);
        for (var level = 0; level < Depth; level++) code = code.Label($"try {level}").Op(CilOperation.Nop);
        for (var level = Depth - 1; level >= 0; level--)
        {
            code = code.Go(CilOperation.Leave, $"rest {level}").Label($"finally {level}").Op(CilOperation.EndFinally).Label($"rest {level}");
        }
        var graph = Graphs.Build(code.Ld(1).Op(CilOperation.Return).Body(regions: static code =>
        [
            .. Enumerable.Range(0, Depth).Reverse().Select(level =>
                Region(CilExceptionRegionKind.Finally, code, $"try {level}", $"finally {level}", $"rest {level}")),
        ]));
        var blocks = Enumerable.Range(0, graph.Blocks.Length).ToImmutableArray();
        ImmutableArray<int>? order = null;
        var thread = new Thread(() => order = new RegionBlockOrderPlanner(new PlannedOrder(blocks), new RegionTreeReader()).Plan(graph), 256 * 1024);

        thread.Start();
        thread.Join();

        Assert.Equal(blocks, order);
    }

    private static string Tree(BlockRange range) => $"{range.First}-{range.Last}" +
        (range.Regions.IsEmpty ? "" : $"{{{string.Join(' ', range.Regions.Select(static region => $"{region.First}-{region.Last}({string.Join(' ', region.Parts.Select(Tree))})"))}}}");

    // A loop in pieces inside a protected block, with one of its steps protected itself, becomes one run there too, and so
    // does the handler's. The block is still entered through its first instruction.
    [Fact]
    public void TheCodeInsideAProtectedBlockAndAHandlerGoesInOrder()
    {
        var code = new IntegerCode().Op(CilOperation.Nop).Label("try").Go(CilOperation.Branch, "test");
        Step(code.Label("step")).Go(CilOperation.Branch, "test");
        code.Label("out").Go(CilOperation.Leave, "end");
        code.Label("test").Load(0).Arg(0).Go(CilOperation.BranchIfLessThanSigned, "body").Go(CilOperation.Branch, "out");
        code.Label("body").Op(CilOperation.Nop);
        Sum(code.Label("inner")).Go(CilOperation.Leave, "step").Label("inner finally").Load(1).Ld(3).Op(CilOperation.Add).Store(1).Op(CilOperation.EndFinally);
        code.Label("finally").Go(CilOperation.Branch, "last").Label("done").Op(CilOperation.EndFinally)
            .Label("last").Load(1).Ld(1000).Op(CilOperation.Add).Store(1).Go(CilOperation.Branch, "done")
            .Label("end").Load(1).Op(CilOperation.Return);
        var body = code.Body([CliValueKind.I4, CliValueKind.I4], static code =>
        [
            Region(CilExceptionRegionKind.Finally, code, "inner", "inner finally", "finally"),
            Region(CilExceptionRegionKind.Finally, code, "try", "finally", "end"),
        ]) with
        { InitializesLocals = true };
        IntegerCode.Validate(body);

        var laid = new BlockLayoutRewriter(Graphs, Planner, Writer).Rewrite(body);

        IntegerCode.Validate(laid);
        for (var count = -1; count < 5; count++) Assert.Equal(IntegerCode.Run(body, count, 0, 0), IntegerCode.Run(laid, count, 0, 0));
        Assert.Equal("Nop Branch->17 Nop LoadLocal:1 LoadLocal:0 Add StoreLocal:1 Leave->13 LoadLocal:1 LoadInt32 Add StoreLocal:1 EndFinally " +
            "LoadLocal:0 LoadInt32 Add StoreLocal:0 LoadLocal:0 LoadArgument:0 BranchIfLessThanSigned->2 Nop Leave->28 " +
            "Nop LoadLocal:1 LoadInt32 Add StoreLocal:1 EndFinally LoadLocal:1 Return", Show(laid));
        Assert.Equal(
        [
            new(CilExceptionRegionKind.Finally, 3, 5, 8, 5, null, null),
            new(CilExceptionRegionKind.Finally, 1, 21, 22, 6, null, null),
        ], laid.ExceptionRegions);
    }

    // As the test of a loop that a protected block begins with, which the order may put after the loop's body.
    [Fact]
    public void AProtectedBlockBeginsWithItsFirstBlockWhateverTheOrder()
    {
        var body = new IntegerCode().Op(CilOperation.Nop).Label("try").Arg(0).Go(CilOperation.BranchIfTrue, "second").Go(CilOperation.Leave, "end")
            .Label("second").Go(CilOperation.Leave, "end").Label("finally").Op(CilOperation.EndFinally).Label("end").Ld(2).Op(CilOperation.Return)
            .Body(regions: static code => [Region(CilExceptionRegionKind.Finally, code, "try", "finally", "end")]);

        var order = new RegionBlockOrderPlanner(new PlannedOrder([0, 3, 2, 1, 4, 5]), new RegionTreeReader()).Plan(Graphs.Build(body));

        Assert.Equal([0, 1, 3, 2, 4, 5], order!.Value);
    }

    // A region no code reaches has no place in the order, and goes.
    [Fact]
    public void ARegionNothingReachesGoes()
    {
        var body = new IntegerCode().Go(CilOperation.Branch, "end").Label("try").Go(CilOperation.Leave, "end")
            .Label("finally").Op(CilOperation.EndFinally).Label("end").Ld(2).Op(CilOperation.Return)
            .Body(regions: static code => [Region(CilExceptionRegionKind.Finally, code, "try", "finally", "end")]);
        var graph = Graphs.Build(body);

        var written = Writer.Write(graph, [0, 3]);

        Assert.Empty(written.ExceptionRegions);
        Assert.Equal("Nop LoadInt32 Return", Show(written));
    }

    // A handler that leaves to the block right after it ends there, also where another block follows it now.
    [Fact]
    public void ALeaveToTheNextBlockDoesNotRunOnIntoIt()
    {
        EntityKey caught = new(new AssemblyIdentity("fixture"), 0x02000001);
        var body = new IntegerCode().Op(CilOperation.Nop).Label("try").Go(CilOperation.Leave, "after")
            .Label("catch").Op(CilOperation.Pop).Go(CilOperation.Leave, "after")
            .Label("after").Arg(0).Go(CilOperation.BranchIfTrue, "end").Ld(1).Op(CilOperation.Return)
            .Label("end").Ld(2).Op(CilOperation.Return)
            .Body(regions: code => [Region(CilExceptionRegionKind.Catch, code, "try", "catch", "after") with { CatchType = caught }]);

        var laid = Writer.Write(Graphs.Build(body), [0, 1, 2, 4, 3, 5]);

        IntegerCode.Validate(laid);
        Assert.Equal("Nop Leave->6 Pop Leave->6 LoadInt32 Return LoadArgument:0 BranchIfFalse->4 LoadInt32 Return", Show(laid));
        Assert.Equal([new(CilExceptionRegionKind.Catch, 1, 1, 2, 2, caught, null)], laid.ExceptionRegions);
    }

    // A protected block and a handler that end in code nothing reaches, which goes on to more of it, end before that code.
    [Fact]
    public void ARegionsDeadCodeGoes()
    {
        var body = new IntegerCode().Op(CilOperation.Nop).Label("try").Go(CilOperation.Leave, "end").Label("dead").Go(CilOperation.Leave, "gone")
            .Label("finally").Ld(1).Store(0).Op(CilOperation.EndFinally).Label("dead too").Go(CilOperation.Branch, "dead too")
            .Label("end").Ld(2).Op(CilOperation.Return).Label("gone").Go(CilOperation.Branch, "dead end").Label("dead end").Ld(3).Op(CilOperation.Return)
            .Body([CliValueKind.I4], static code => [Region(CilExceptionRegionKind.Finally, code, "try", "finally", "end")]) with
        { InitializesLocals = true };
        IntegerCode.Validate(body);

        var laid = new BlockLayoutRewriter(Graphs, Planner, Writer).Rewrite(body);

        IntegerCode.Validate(laid);
        Assert.Equal("Nop Leave->5 LoadInt32 StoreLocal:0 EndFinally LoadInt32 Return", Show(laid));
        Assert.Equal([new(CilExceptionRegionKind.Finally, 1, 1, 2, 3, null, null)], laid.ExceptionRegions);
    }

    // A handler that is the method's last code, and is moved ahead of code before it.
    [Fact]
    public void ARegionAtTheMethodsEndMoves()
    {
        var body = new IntegerCode().Arg(0).Go(CilOperation.BranchIfTrue, "enter").Label("out").Ld(2).Op(CilOperation.Return)
            .Label("enter").Op(CilOperation.Nop).Label("try").Go(CilOperation.Leave, "out")
            .Label("finally").Ld(1).Store(0).Op(CilOperation.EndFinally)
            .Body([CliValueKind.I4], static code => [Region(CilExceptionRegionKind.Finally, code, "try", "finally", null)]) with
        { InitializesLocals = true };
        IntegerCode.Validate(body);

        var laid = Writer.Write(Graphs.Build(body), [0, 2, 3, 4, 1]);

        IntegerCode.Validate(laid);
        Assert.Equal("LoadArgument:0 BranchIfFalse->7 Nop Leave->7 LoadInt32 StoreLocal:0 EndFinally LoadInt32 Return", Show(laid));
        Assert.Equal([new(CilExceptionRegionKind.Finally, 3, 1, 4, 3, null, null)], laid.ExceptionRegions);
    }

    // What runs after a handler alone has a place too.
    [Fact]
    public void CodeOnlyAHandlerLeadsToStays()
    {
        EntityKey caught = new(new AssemblyIdentity("fixture"), 0x02000001);
        var body = new IntegerCode().Op(CilOperation.Nop).Label("try").Ld(6).Arg(0).Op(CilOperation.Divide).Store(0).Go(CilOperation.Leave, "end")
            .Label("catch").Op(CilOperation.Pop).Go(CilOperation.Leave, "after").Label("after").Ld(100).Store(0).Go(CilOperation.Branch, "end")
            .Label("end").Load(0).Op(CilOperation.Return)
            .Body([CliValueKind.I4], code => [Region(CilExceptionRegionKind.Catch, code, "try", "catch", "after") with { CatchType = caught }]) with
        { InitializesLocals = true };
        IntegerCode.Validate(body);

        var laid = new BlockLayoutRewriter(Graphs, Planner, Writer).Rewrite(body);

        IntegerCode.Validate(laid);
        Assert.Equal((3, 100), (IntegerCode.Run(laid, 2, 0, 0), IntegerCode.Run(laid, 0, 0, 0)));
        Assert.Equal(body.Instructions.Count(static instruction => instruction.Operation == CilOperation.Leave),
            laid.Instructions.Count(static instruction => instruction.Operation == CilOperation.Leave));
    }

    // Nothing in this protected block throws, and the graph has no way from a filter to its handler.
    [Fact]
    public void CodeAfterAFiltersHandlerStays()
    {
        var body = new IntegerCode().Op(CilOperation.Nop).Label("try").Go(CilOperation.Leave, "end")
            .Label("filter").Op(CilOperation.Pop).Ld(1).Op(CilOperation.EndFilter).Label("handler").Op(CilOperation.Pop).Go(CilOperation.Leave, "after")
            .Label("end").Ld(1).Op(CilOperation.Return).Label("after").Ld(2).Op(CilOperation.Return)
            .Body(regions: static code => [Region(CilExceptionRegionKind.Filter, code, "try", "handler", "end") with { TryLength = 1, FilterOffset = code["filter"] }]);

        var laid = new BlockLayoutRewriter(Graphs, Planner, Writer).Rewrite(body);

        IntegerCode.Validate(laid);
        Assert.Equal("Nop Leave->7 Pop LoadInt32 EndFilter Pop Leave->9 LoadInt32 Return LoadInt32 Return", Show(laid));
    }

    // An exception filter moves with its region.
    [Fact]
    public void AnExceptionFilterKeepsItsPlace()
    {
        var body = new IntegerCode().Op(CilOperation.Nop).Op(CilOperation.Nop).Label("try").Go(CilOperation.Leave, "after")
            .Label("filter").Op(CilOperation.Pop).Ld(1).Op(CilOperation.EndFilter)
            .Label("handler").Op(CilOperation.Pop).Go(CilOperation.Leave, "after").Label("after").Ld(1).Op(CilOperation.Return)
            .Body(regions: static code => [Region(CilExceptionRegionKind.Filter, code, "try", "handler", "after") with { TryLength = 1, FilterOffset = code["filter"] }]);
        var graph = Graphs.Build(body);

        var laid = Writer.Write(graph, [.. graph.Blocks.Select(static block => block.Index)]);

        IntegerCode.Validate(laid);
        Assert.Equal("Nop Leave->7 Pop LoadInt32 EndFilter Pop Leave->7 LoadInt32 Return", Show(laid));
        Assert.Equal([new(CilExceptionRegionKind.Filter, 1, 1, 5, 2, null, 2)], laid.ExceptionRegions);
    }

    // The throw of a check in the filter is planned behind the code that goes on, and that code ends the filter.
    [Fact]
    public void AFilterEndsWithItsEndfilter()
    {
        var body = new IntegerCode().Op(CilOperation.Nop).Label("try").Go(CilOperation.Leave, "after")
            .Label("filter").Op(CilOperation.Pop).Arg(0).Go(CilOperation.BranchIfTrue, "go on").Op(CilOperation.LoadNull).Op(CilOperation.Throw)
            .Label("go on").Arg(1).Go(CilOperation.BranchIfTrue, "yes").Ld(0).Go(CilOperation.Branch, "end filter")
            .Label("yes").Ld(1).Label("end filter").Op(CilOperation.EndFilter)
            .Label("handler").Op(CilOperation.Pop).Go(CilOperation.Leave, "after").Label("after").Ld(1).Op(CilOperation.Return)
            .Body(regions: static code => [Region(CilExceptionRegionKind.Filter, code, "try", "handler", "after") with { TryLength = 1, FilterOffset = code["filter"] }]);
        var graph = Graphs.Build(body);
        var backward = new FixedOrder([0, 1, .. Enumerable.Range(2, graph.Blocks.Length - 2).Reverse()]);

        foreach (var planner in new[] { Planner, new RegionBlockOrderPlanner(backward, new RegionTreeReader()) })
        {
            var laid = new BlockLayoutRewriter(Graphs, planner, Writer).Rewrite(body);

            IntegerCode.Validate(laid);
            var region = Assert.Single(laid.ExceptionRegions);
            Assert.Equal(CilOperation.EndFilter, laid.Instructions.Last(instruction => instruction.Offset < region.HandlerOffset).Operation);
            Assert.Single(laid.Instructions, static instruction => instruction.Operation == CilOperation.Throw);
        }
    }

    // Nothing reaches the end of a filter that always throws. It stays, and the other code nothing reaches goes.
    [Fact]
    public void AFilterThatAlwaysThrowsKeepsItsEndfilter()
    {
        var body = new IntegerCode().Op(CilOperation.Nop).Label("try").Go(CilOperation.Leave, "after")
            .Label("filter").Op(CilOperation.Pop).Op(CilOperation.LoadNull).Op(CilOperation.Throw)
            .Label("dead").Ld(5).Op(CilOperation.Pop).Go(CilOperation.Branch, "end filter")
            .Label("end filter").Ld(0).Op(CilOperation.EndFilter)
            .Label("handler").Op(CilOperation.Pop).Go(CilOperation.Leave, "after").Label("after").Ld(1).Op(CilOperation.Return)
            .Body(regions: static code => [Region(CilExceptionRegionKind.Filter, code, "try", "handler", "after") with { TryLength = 1, FilterOffset = code["filter"] }]);

        var laid = new BlockLayoutRewriter(Graphs, Planner, Writer).Rewrite(body);

        IntegerCode.Validate(laid);
        Assert.Equal("Nop Leave->9 Pop LoadNull Throw LoadInt32 EndFilter Pop Leave->9 LoadInt32 Return", Show(laid));
    }

    // A protected block nothing reaches goes with its filter.
    [Fact]
    public void AFilterNothingReachesGoes()
    {
        var body = new IntegerCode().Ld(1).Op(CilOperation.Return).Label("before").Op(CilOperation.Nop).Label("try").Go(CilOperation.Leave, "after")
            .Label("filter").Op(CilOperation.Pop).Ld(1).Op(CilOperation.EndFilter)
            .Label("handler").Op(CilOperation.Pop).Go(CilOperation.Leave, "after").Label("after").Ld(2).Op(CilOperation.Return)
            .Body(regions: static code => [Region(CilExceptionRegionKind.Filter, code, "try", "handler", "after") with { TryLength = 1, FilterOffset = code["filter"] }]);

        var laid = new BlockLayoutRewriter(Graphs, Planner, Writer).Rewrite(body);

        IntegerCode.Validate(laid);
        Assert.Equal("LoadInt32 Return", Show(laid));
        Assert.Empty(laid.ExceptionRegions);
    }

    private sealed class FixedOrder(ImmutableArray<int> order) : IBlockOrderPlanner
    {
        public ImmutableArray<int>? Plan(ControlFlowGraph graph) => order;
    }

    // Two ways into one cycle.
    private static IntegerCode Irreducible() => new IntegerCode().Arg(0).Go(CilOperation.BranchIfTrue, "second")
        .Label("first").Load(0).Ld(1).Op(CilOperation.Add).Store(0).Label("second").Load(0).Arg(1)
        .Go(CilOperation.BranchIfLessThanSigned, "first").Load(0).Op(CilOperation.Return);

    [Theory]
    [InlineData("irreducible")]
    [InlineData("bounds proof")]
    [InlineData("check proof")]
    public void ABodyThatCannotMoveStaysAsItIs(string why)
    {
        var plain = Body(new IntegerCode().Go(CilOperation.Branch, "end").Label("end").Ld(2).Op(CilOperation.Return));
        var body = why switch
        {
            "irreducible" => Body(Irreducible()),
            "bounds proof" => plain with { ArrayBoundsProof = new(plain.Instructions, plain.Locals, plain.LocalSignatureTypes, []) },
            _ => plain with { IntegerCheckProof = new(plain.Instructions, [], []) },
        };

        Assert.Same(body, new BlockLayoutRewriter(Graphs, Planner, Writer).Rewrite(body));
    }

    [Fact]
    public void OnlyBranchesWithoutAnOrderAreTurnedAround() =>
        Assert.Null(new BranchInverter().Invert(CilOperation.BranchIfLessThanSigned));

    // A block that ends in a nop goes on to the next one, by a branch where another block follows it now.
    [Theory]
    [InlineData(new[] { 0, 1, 2 }, "LoadArgument:0 BranchIfTrue->4 LoadInt32 StoreLocal:0 LoadLocal:0 Return")]
    [InlineData(new[] { 0, 2, 1 }, "LoadArgument:0 BranchIfFalse->4 LoadLocal:0 Return LoadInt32 StoreLocal:0 Branch->2")]
    public void ANopAtABlocksEndGoes(int[] order, string expected)
    {
        var body = Body(new IntegerCode().Arg(0).Go(CilOperation.BranchIfTrue, "end").Ld(1).Store(0).Op(CilOperation.Nop)
            .Label("end").Load(0).Op(CilOperation.Return));
        var laid = Writer.Write(Graphs.Build(body), [.. order]);

        IntegerCode.Validate(laid);
        Assert.Equal(expected, Show(laid));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new BlockLayoutRewriter(null!, Planner, Writer));
        Assert.Throws<ArgumentNullException>(() => new BlockLayoutRewriter(Graphs, null!, Writer));
        Assert.Throws<ArgumentNullException>(() => new BlockLayoutRewriter(Graphs, Planner, null!));
        Assert.Throws<ArgumentNullException>(() => new BlockLayoutRewriter(Graphs, Planner, Writer).Rewrite(null!));
        Assert.Throws<ArgumentNullException>(() => new BlockOrderPlanner(null!, new LoopNestForestBuilder()));
        Assert.Throws<ArgumentNullException>(() => new BlockOrderPlanner(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()), null!));
        Assert.Throws<ArgumentNullException>(() => Orders.Plan(null!));
        Assert.Throws<ArgumentNullException>(() => new RegionBlockOrderPlanner(null!, new RegionTreeReader()));
        Assert.Throws<ArgumentNullException>(() => new RegionBlockOrderPlanner(Orders, null!));
        Assert.Throws<ArgumentNullException>(() => Planner.Plan(null!));
        Assert.Throws<ArgumentNullException>(() => new RegionTreeReader().Read(null!));
        Assert.Throws<ArgumentNullException>(() => new OrderedBlockWriter(null!));
        Assert.Throws<ArgumentNullException>(() => Writer.Write(null!, []));
    }

    private sealed class PlannedOrder(ImmutableArray<int> order) : IBlockOrderPlanner
    {
        public ImmutableArray<int>? Plan(ControlFlowGraph graph) => order;
    }
}
