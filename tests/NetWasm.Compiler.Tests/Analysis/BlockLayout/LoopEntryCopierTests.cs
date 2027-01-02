// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.BlockLayout;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.BlockLayout;

using static Fusion.ShownBodies;

// A loop whose start only leads into a loop inside it becomes one loop with it.
public sealed class LoopEntryCopierTests
{
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private static readonly ControlFlowDominanceAnalyzer Dominance = new(new DominatorTreeBuilder());
    private static readonly LoopEntryFinder Finder = new(Dominance, new LoopNestForestBuilder());
    private static readonly LoopEntryCopier Copier = new(Graphs, Finder);

    private static CilMethodBody Body(IntegerCode code, Func<IntegerCode, CilExceptionRegion[]>? regions = null) =>
        code.Body([CliValueKind.I4, CliValueKind.I4], regions) with { InitializesLocals = true };

    // The body copied, valid still, and with the same results.
    private static CilMethodBody Copied(CilMethodBody body)
    {
        IntegerCode.Validate(body);
        var copied = Copier.Rewrite(body);
        IntegerCode.Validate(copied);
        for (var a = -1; a < 9; a++) Assert.Equal(IntegerCode.Run(body, a, 1, 3), IntegerCode.Run(copied, a, 1, 3));
        return copied;
    }

    private static int Loops(CilMethodBody body)
    {
        var graph = Graphs.Build(body);
        return new LoopNestForestBuilder().Build(graph, Dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks))!.Nests.Length;
    }

    // As an iterator that gives the odd numbers leaves it: local 0 holds its place, which the inner loop steps past each even
    // one, and the consumer adds what it gives.
    private static IntegerCode Filter(IntegerCode code, params CilOperation[] first) => first
        .Aggregate(code.Label("outer"), static (code, operation) => code.Op(operation)).Load(0).Ld(1).Op(CilOperation.Add).Store(0)
        .Label("inner").Load(0).Arg(0).Go(CilOperation.BranchIfGreaterThanOrEqualSigned, "out")
        .Load(0).Ld(1).Op(CilOperation.BitwiseAnd).Go(CilOperation.BranchIfTrue, "given")
        .Load(0).Ld(1).Op(CilOperation.Add).Store(0).Go(CilOperation.Branch, "inner")
        .Label("given").Load(1).Load(0).Op(CilOperation.Add).Store(1).Go(CilOperation.Branch, "outer");

    [Fact]
    public void AFiltersTwoLoopsBecomeOne()
    {
        var body = Body(Filter(new IntegerCode()).Label("out").Load(1).Op(CilOperation.Return));

        var copied = Copied(body);

        Assert.Equal((2, 1), (Loops(body), Loops(copied)));
        Assert.Equal(body.MaxStack, copied.MaxStack);
        Assert.EndsWith("StoreLocal:1 LoadLocal:0 LoadInt32 Add StoreLocal:0 Branch->4 LoadLocal:1 Return", Show(copied));
    }

    // The block that goes back is laid out just before the loop's start and runs into it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ABlockThatRunsIntoTheStartGetsTheCodeToo(bool afterATest)
    {
        var code = new IntegerCode().Go(CilOperation.Branch, "outer")
            .Label("given").Load(1).Load(0).Op(CilOperation.Add).Store(1);
        if (afterATest) code.Load(1).Ld(30).Go(CilOperation.BranchIfGreaterThanSigned, "out");
        var body = Body(code
            .Label("outer").Load(0).Ld(1).Op(CilOperation.Add).Store(0)
            .Label("inner").Load(0).Arg(0).Go(CilOperation.BranchIfGreaterThanOrEqualSigned, "out")
            .Load(0).Ld(1).Op(CilOperation.BitwiseAnd).Go(CilOperation.BranchIfTrue, "given")
            .Load(0).Ld(1).Op(CilOperation.Add).Store(0).Go(CilOperation.Branch, "inner")
            .Label("out").Load(1).Op(CilOperation.Return));

        var copied = Copied(body);

        Assert.Equal((2, 1), (Loops(body), Loops(copied)));
        Assert.Equal(body.Instructions.Length + 5, copied.Instructions.Length);
    }

    // Code nothing reaches gets no copy, and a copy has none of the header's nops.
    [Fact]
    public void ADeadBranchBackStaysAndNopsAreNotCopied()
    {
        var code = Filter(new IntegerCode(), CilOperation.Nop).Label("out").Load(1).Op(CilOperation.Return).Go(CilOperation.Branch, "outer");

        Assert.EndsWith("StoreLocal:1 LoadLocal:0 LoadInt32 Add StoreLocal:0 Branch->5 LoadLocal:1 Return Branch->0", Show(Copied(Body(code))));
    }

    // Both ways back get a copy.
    [Fact]
    public void EachBranchBackGetsTheCode()
    {
        var body = Body(new IntegerCode()
            .Label("outer").Load(0).Ld(1).Op(CilOperation.Add).Store(0)
            .Label("inner").Load(0).Arg(0).Go(CilOperation.BranchIfGreaterThanOrEqualSigned, "out")
            .Load(0).Ld(1).Op(CilOperation.BitwiseAnd).Go(CilOperation.BranchIfTrue, "given")
            .Load(0).Ld(1).Op(CilOperation.Add).Store(0).Go(CilOperation.Branch, "inner")
            .Label("given").Load(0).Ld(3).Go(CilOperation.BranchIfEqual, "three").Load(1).Ld(1).Op(CilOperation.Add).Store(1).Go(CilOperation.Branch, "outer")
            .Label("three").Load(1).Ld(100).Op(CilOperation.Add).Store(1).Go(CilOperation.Branch, "outer")
            .Label("out").Load(1).Op(CilOperation.Return));

        var copied = Copied(body);

        Assert.Equal((2, 1), (Loops(body), Loops(copied)));
        Assert.Equal(body.Instructions.Length + 8, copied.Instructions.Length);
    }

    // The loop is in a protected block with all of its code, and a second one is apart.
    [Fact]
    public void ALoopInsideAProtectedBlockIsCopiedToo()
    {
        var code = Filter(new IntegerCode().Op(CilOperation.Nop).Label("try"));
        var body = Body(code.Label("out").Go(CilOperation.Leave, "end")
            .Label("finally").Load(1).Ld(1000).Op(CilOperation.Add).Store(1).Op(CilOperation.EndFinally).Label("end").Load(1).Op(CilOperation.Return),
            static code => [new(CilExceptionRegionKind.Finally, code["try"], code["finally"] - code["try"], code["finally"], code["end"] - code["finally"], null, null)]);

        Assert.Equal((2, 1), (Loops(body), Loops(Copied(body))));
    }

    // A copy runs where the branch back is, so the head's code must have the same handlers there. It always has: a branch from
    // outside a protected block to its first instruction, which could start such a head, is no valid code.
    [Fact]
    public void NothingGoesBackIntoAProtectedBlockFromOutsideIt()
    {
        var body = Body(new IntegerCode()
            .Label("outer").Ld(100).Arg(0).Op(CilOperation.Divide).Store(0)
            .Label("inner").Load(1).Load(0).Op(CilOperation.Add).Store(1).Load(0).Ld(7).Op(CilOperation.Subtract).Store(0)
            .Load(0).Ld(0).Go(CilOperation.BranchIfGreaterThanSigned, "inner").Go(CilOperation.Leave, "after")
            .Label("catch").Op(CilOperation.Pop).Go(CilOperation.Leave, "out")
            .Label("after").Arg(0).Ld(1).Op(CilOperation.Subtract).Op(CilOperation.StoreArgument, 0).Go(CilOperation.Branch, "outer")
            .Label("out").Load(1).Op(CilOperation.Return),
            static code => [new(CilExceptionRegionKind.Catch, 0, code["catch"], code["catch"], code["after"] - code["catch"], null, null)
            {
                CatchTypeIdentity = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false),
            }]);

        var refused = Assert.Throws<CompilerException>(() => Copier.Rewrite(body));

        Assert.Contains("branch crosses an exception-region boundary", refused.Message);
    }

    public static TheoryData<string> Kept => ["one loop", "tests first", "conditional back", "leaves back", "enters a protected block", "bounds proof", "check proof", "irreducible"];

    [Theory]
    [MemberData(nameof(Kept))]
    public void AnyOtherLoopStays(string why)
    {
        var filter = Body(Filter(new IntegerCode()).Label("out").Load(1).Op(CilOperation.Return));
        var body = why switch
        {
            "one loop" => Body(new IntegerCode().Label("test").Load(0).Arg(0).Go(CilOperation.BranchIfGreaterThanOrEqualSigned, "out")
                .Load(0).Ld(1).Op(CilOperation.Add).Store(0).Go(CilOperation.Branch, "test").Label("out").Load(0).Op(CilOperation.Return)),
            // The outer loop has a test of its own before the inner one.
            "tests first" => Body(new IntegerCode()
                .Label("outer").Load(0).Arg(0).Go(CilOperation.BranchIfGreaterThanOrEqualSigned, "out")
                .Label("inner").Load(0).Ld(1).Op(CilOperation.Add).Store(0).Load(0).Ld(1).Op(CilOperation.BitwiseAnd).Go(CilOperation.BranchIfTrue, "inner")
                .Go(CilOperation.Branch, "outer").Label("out").Load(0).Op(CilOperation.Return)),
            "conditional back" => Body(new IntegerCode()
                .Label("outer").Load(0).Ld(1).Op(CilOperation.Add).Store(0)
                .Label("inner").Load(0).Ld(1).Op(CilOperation.Add).Store(0).Load(0).Ld(1).Op(CilOperation.BitwiseAnd).Go(CilOperation.BranchIfTrue, "inner")
                .Load(0).Arg(0).Go(CilOperation.BranchIfLessThanSigned, "outer").Load(0).Op(CilOperation.Return)),
            "leaves back" => Body(new IntegerCode()
                .Label("outer").Load(0).Ld(1).Op(CilOperation.Add).Store(0)
                .Label("inner").Load(0).Ld(1).Op(CilOperation.Add).Store(0).Load(0).Ld(1).Op(CilOperation.BitwiseAnd).Go(CilOperation.BranchIfTrue, "inner")
                .Load(0).Arg(0).Go(CilOperation.BranchIfGreaterThanOrEqualSigned, "out").Op(CilOperation.Nop)
                .Label("try").Go(CilOperation.Leave, "outer").Label("finally").Op(CilOperation.EndFinally)
                .Label("out").Load(0).Op(CilOperation.Return),
                static code => [new(CilExceptionRegionKind.Finally, code["try"], 1, code["finally"], 1, null, null)]),
            // The inner loop starts a protected block, which the code before it alone may enter.
            "enters a protected block" => Body(new IntegerCode()
                .Label("outer").Load(0).Ld(1).Op(CilOperation.Add).Store(0)
                .Label("try").Load(0).Ld(1).Op(CilOperation.Add).Store(0).Load(0).Ld(1).Op(CilOperation.BitwiseAnd).Go(CilOperation.BranchIfTrue, "try")
                .Go(CilOperation.Leave, "after").Label("finally").Op(CilOperation.EndFinally)
                .Label("after").Load(0).Arg(0).Go(CilOperation.BranchIfGreaterThanOrEqualSigned, "out").Go(CilOperation.Branch, "outer")
                .Label("out").Load(0).Op(CilOperation.Return),
                static code => [new(CilExceptionRegionKind.Finally, code["try"], code["finally"] - code["try"], code["finally"], 1, null, null)]),
            "bounds proof" => filter with { ArrayBoundsProof = new(filter.Instructions, filter.Locals, filter.LocalSignatureTypes, []) },
            "check proof" => filter with { IntegerCheckProof = new(filter.Instructions, [], []) },
            _ => Body(new IntegerCode().Arg(0).Go(CilOperation.BranchIfTrue, "second")
                .Label("first").Load(0).Ld(1).Op(CilOperation.Add).Store(0).Label("second").Load(0).Arg(1)
                .Go(CilOperation.BranchIfLessThanSigned, "first").Load(0).Op(CilOperation.Return)),
        };

        IntegerCode.Validate(body);

        Assert.Same(body, Copier.Rewrite(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new LoopEntryCopier(null!, Finder));
        Assert.Throws<ArgumentNullException>(() => new LoopEntryCopier(Graphs, null!));
        Assert.Throws<ArgumentNullException>(() => Copier.Rewrite(null!));
        Assert.Throws<ArgumentNullException>(() => new LoopEntryFinder(null!, new LoopNestForestBuilder()));
        Assert.Throws<ArgumentNullException>(() => new LoopEntryFinder(Dominance, null!));
        Assert.Throws<ArgumentNullException>(() => Finder.Find(null!));
    }
}
