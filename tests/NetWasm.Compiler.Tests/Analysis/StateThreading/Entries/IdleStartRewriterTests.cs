// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.StateThreading.Entries;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading.Entries;

using static SequenceMachines;

// The code of a protected block that runs before there is anything to dispose, moved out before the block.
public sealed class IdleStartRewriterTests
{
    private const int Source = 1;
    private const int Held = 2;
    private const int Element = 3;
    private const int Other = 4;
    private static readonly ImmutableArray<CliValueKind> Locals =
        [CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.ManagedReference, CliValueKind.I4, CliValueKind.ManagedReference];

    private static IdleStartRewriter Rewriter() => new(Graphs, new IdleStartPlanner(Stacks(), [new NullHandlerReader()], Quiet, new Boxes()), Writer());

    private static IntegerCode Divides(IntegerCode code, int argument) => code.Ld(1).Arg(argument).Op(CilOperation.Divide).Op(CilOperation.Pop);

    private static CilExceptionRegion Caught(IntegerCode code, string end) => Region(CilExceptionRegionKind.Catch, code, "try", "catch", end) with
    {
        CatchType = new EntityKey(new AssemblyIdentity("fixture"), 0x02000003),
    };

    private static IntegerCode Clears(IntegerCode code, int local) => code.Op(CilOperation.LoadLocalAddress, local)
        .Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference)));

    // Gets what it holds in one of two ways, the first of which throws where b is 0, then counts to a, throwing at element c.
    // The handler disposes what is held.
    private static CilMethodBody Loop(CilExceptionRegionKind kind, string why = "")
    {
        var code = new IntegerCode().Op(CilOperation.Nop);
        if (why.StartsWith("clears", StringComparison.Ordinal)) Clears(code, Other);
        if (why == "something held before") code.Load(Source).Store(Held);
        else if (why != "nothing stored before") code.Op(CilOperation.LoadNull).Store(Held);
        if (why == "clears what is read before it") code.Load(Other).Op(CilOperation.Pop);
        code.Op(CilOperation.Nop).Label("try");
        if (why.EndsWith("leaves at the start", StringComparison.Ordinal))
        {
            code.Arg(2).Go(CilOperation.BranchIfTrue, "stays").Add(Log, 40).Go(CilOperation.Leave, "end").Label("stays");
        }
        code.Arg(0).Go(CilOperation.BranchIfFalse, "other");
        if (why == "a protected block in it")
        {
            code.Label("inner").Go(CilOperation.Leave, "after inner").Label("inner finally").Op(CilOperation.EndFinally).Label("after inner");
        }
        Divides(code.Label("first"), 1).Add(Log, 1);
        if (why == "null stored again") code.Op(CilOperation.LoadNull).Store(Held);
        if (why == "a value waits") code.Ld(5);
        if (why == "one store of two values") code.Load(Source).Go(CilOperation.Branch, "store");
        else if (why != "never stored") code.Load(why == "makes no box" ? Other : Source).Store(Held);
        if (why == "throws after the store") Divides(code, 2);
        if (why == "leaves after the store") code.Go(CilOperation.Leave, "end");
        else if (why != "one store of two values") code.Go(CilOperation.Branch, why == "a value waits" ? "waited" : "test");
        code.Label("other").Add(Log, 2);
        if (why == "a value waits") code.Ld(5);
        if (why == "one store of two values") code.Load(Source).Label("store").Store(Held);
        else if (why != "never stored") code.Load(why == "makes no box" ? Other : Source).Store(Held);
        code.Go(CilOperation.Branch, why switch { "a value waits" => "waited", "two ways on" => "next", _ => "test" });
        if (why == "a value waits") code.Label("waited").Op(CilOperation.Pop).Go(CilOperation.Branch, "test");
        code.Label("next").Add(Log, 10).Ld(1).Load(Element).Arg(2).Op(CilOperation.Subtract).Op(CilOperation.Divide).Op(CilOperation.Pop)
            .Load(Element).Ld(1).Op(CilOperation.Add).Store(Element);
        if (why == "goes back to it") code.Load(Element).Ld(5).Go(CilOperation.BranchIfGreaterThanSigned, "first");
        if (why == "starts again") code.Load(Element).Ld(5).Go(CilOperation.BranchIfGreaterThanSigned, "try");
        if (why == "a protected block after it")
        {
            Divides(code.Label("inner"), 1).Go(CilOperation.Leave, "after inner").Label("inner finally").Add(Log, 100_000).Op(CilOperation.EndFinally).Label("after inner");
        }
        code.Label("test").Load(Element).Arg(0).Go(CilOperation.BranchIfLessThanSigned, "next").Go(CilOperation.Leave, "end").Label("handler");
        if (why == "the handler does more") code.Add(Log, 5000);
        code.Load(Held).Go(why == "tests the opposite" ? CilOperation.BranchIfTrue : CilOperation.BranchIfFalse, "handled").Add(Log, 1000).Label("handled").Op(CilOperation.Nop);
        if (why == "the null leads to code") code.Add(Log, 7000);
        if (why.StartsWith("clears", StringComparison.Ordinal))
        {
            Clears(code, Other).Op(CilOperation.LoadNull).Store(Held).Ld(0).Store(why == "clears what is read after it" ? Log : Element);
        }
        code.Op(CilOperation.EndFinally).Label("end");
        if (why.EndsWith("address is taken", StringComparison.Ordinal))
        {
            // In code that never runs, as the runner knows no addresses.
            code.Go(CilOperation.Branch, "last").Op(CilOperation.LoadLocalAddress, why == "its address is taken" ? Held : Source).Op(CilOperation.Pop).Label("last");
        }
        if (why == "clears what is used after it") code.Op(CilOperation.LoadLocalAddress, Other).Op(CilOperation.Pop);
        if (why == "clears where the method catches") code.Go(CilOperation.Leave, "caught").Label("catch").Op(CilOperation.Pop).Go(CilOperation.Leave, "caught").Label("caught");
        return code.Load(Log).Op(CilOperation.Return).Body(Locals, code =>
        [
            .. why.StartsWith("a protected block", StringComparison.Ordinal)
                ? new[] { Region(CilExceptionRegionKind.Finally, code, "inner", "inner finally", "after inner") } : [],
            Region(kind, code, "try", "handler", "end"),
            .. why == "clears where the method catches" ? new[] { Caught(code, "caught") } : [],
        ]) with
        {
            InitializesLocals = true,
        };
    }

    // Also where the start stores the null once more, where its two ways meet before the store, and where the loop protects a
    // part of its own.
    [Theory]
    [InlineData(CilExceptionRegionKind.Fault, "")]
    [InlineData(CilExceptionRegionKind.Finally, "")]
    [InlineData(CilExceptionRegionKind.Finally, "null stored again")]
    [InlineData(CilExceptionRegionKind.Finally, "one store of two values")]
    [InlineData(CilExceptionRegionKind.Finally, "another address is taken")]
    [InlineData(CilExceptionRegionKind.Fault, "leaves at the start")]
    [InlineData(CilExceptionRegionKind.Finally, "leaves at the start")]
    [InlineData(CilExceptionRegionKind.Fault, "a protected block after it")]
    [InlineData(CilExceptionRegionKind.Finally, "a protected block after it")]
    public void TheBlockStartsOnceSomethingIsHeld(CilExceptionRegionKind kind, string why)
    {
        var body = Loop(kind, why);
        IntegerCode.Validate(body);

        var written = Rewriter().Rewrite(body);

        IntegerCode.Validate(written);
        var region = written.ExceptionRegions[^1];
        Assert.Equal(kind, region.Kind);
        Assert.All(written.Instructions.Where(static instruction => instruction.Operation == CilOperation.StoreLocal && instruction.Operand is CilOperand.Index { Value: Held }),
            store => Assert.True(store.Offset < region.TryOffset));
        for (var a = -1; a < 4; a++)
        {
            for (var b = 0; b < 2; b++)
            {
                for (var c = -1; c < 4; c++)
                {
                    foreach (var source in new[] { 0, 7 }) Assert.Equal(IntegerCode.Run(body, a, b, c, [0, source]), IntegerCode.Run(written, a, b, c, [0, source]));
                }
            }
        }
    }

    // The handler may do something for code before the store, or after it, or the two cannot be told apart.
    [Theory]
    [InlineData("something held before")]
    [InlineData("nothing stored before")]
    [InlineData("never stored")]
    [InlineData("makes no box")]
    [InlineData("throws after the store")]
    [InlineData("leaves after the store")]
    [InlineData("two ways on")]
    [InlineData("a value waits")]
    [InlineData("goes back to it")]
    [InlineData("starts again")]
    [InlineData("a protected block in it")]
    [InlineData("the handler does more")]
    [InlineData("tests the opposite")]
    [InlineData("the null leads to code")]
    [InlineData("its address is taken")]
    [InlineData("clears what is read after it")]
    [InlineData("clears what is read before it")]
    [InlineData("clears what is used after it")]
    [InlineData("clears where the method catches")]
    [InlineData("clears, and leaves at the start")]
    public void AnyOtherBlockStays(string why)
    {
        var body = Loop(CilExceptionRegionKind.Finally, why);
        IntegerCode.Validate(body);

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    // The exception goes on out of the method, so nothing sees that these keep their values.
    [Theory]
    [InlineData(CilExceptionRegionKind.Fault)]
    [InlineData(CilExceptionRegionKind.Finally)]
    public void AHandlerMayClearWhatOnlyItsBlockReads(CilExceptionRegionKind kind)
    {
        var body = Loop(kind, "clears");
        IntegerCode.Validate(body);

        var written = Rewriter().Rewrite(body);

        IntegerCode.Validate(written);
        Assert.True(Assert.Single(written.ExceptionRegions).TryOffset > body.ExceptionRegions[0].TryOffset);
    }

    // A catch goes on after the exception.
    [Fact]
    public void ACatchAndABodyWithNoProtectedBlockStay()
    {
        var caught = new IntegerCode().Op(CilOperation.LoadNull).Store(Held).Label("try").Load(Source).Store(Held).Go(CilOperation.Leave, "end")
            .Label("catch").Op(CilOperation.Pop).Go(CilOperation.Leave, "end").Label("end").Ld(1).Op(CilOperation.Return)
            .Body(Locals, static code => [Caught(code, "end")]);
        var plain = new IntegerCode().Ld(1).Op(CilOperation.Return).Body();

        Assert.Same(caught, Rewriter().Rewrite(caught));
        Assert.Same(plain, Rewriter().Rewrite(plain));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var planner = new IdleStartPlanner(Stacks(), [new NullHandlerReader()], Quiet, new Boxes());
        Assert.Throws<ArgumentNullException>(() => new IdleStartPlanner(null!, [], Quiet, new Boxes()));
        Assert.Throws<ArgumentNullException>(() => new IdleStartPlanner(Stacks(), null!, Quiet, new Boxes()));
        Assert.Throws<ArgumentNullException>(() => new IdleStartPlanner(Stacks(), [], null!, new Boxes()));
        Assert.Throws<ArgumentNullException>(() => new IdleStartPlanner(Stacks(), [], Quiet, null!));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(null!));
        Assert.Throws<ArgumentNullException>(() => new IdleStartRewriter(null!, planner, Writer()));
        Assert.Throws<ArgumentNullException>(() => new IdleStartRewriter(Graphs, null!, Writer()));
        Assert.Throws<ArgumentNullException>(() => new IdleStartRewriter(Graphs, planner, null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }

    // The runner makes no objects, so a load of the source stands for a box.
    private sealed class Boxes : IReplaceableObjectTypeReader
    {
        public CliTypeIdentity? Read(CilInstruction instruction) =>
            instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: Source } } ? KnownArguments.KnownArgumentTestKit.Point : null;
    }
}
