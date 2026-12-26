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
    private static readonly BlockOrderPlanner Planner =
        new(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()), new LoopNestForestBuilder());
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

    // Two ways into one cycle.
    private static IntegerCode Irreducible() => new IntegerCode().Arg(0).Go(CilOperation.BranchIfTrue, "second")
        .Label("first").Load(0).Ld(1).Op(CilOperation.Add).Store(0).Label("second").Load(0).Arg(1)
        .Go(CilOperation.BranchIfLessThanSigned, "first").Load(0).Op(CilOperation.Return);

    [Theory]
    [InlineData("irreducible")]
    [InlineData("protected")]
    [InlineData("bounds proof")]
    [InlineData("check proof")]
    public void ABodyThatCannotMoveStaysAsItIs(string why)
    {
        var plain = Body(new IntegerCode().Go(CilOperation.Branch, "end").Label("end").Ld(2).Op(CilOperation.Return));
        var body = why switch
        {
            "irreducible" => Body(Irreducible()),
            "protected" => plain with { ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null)] },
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
        Assert.Throws<ArgumentNullException>(() => Planner.Plan(null!));
        Assert.Throws<ArgumentNullException>(() => new OrderedBlockWriter(null!));
        Assert.Throws<ArgumentNullException>(() => Writer.Write(null!, []));
    }
}
