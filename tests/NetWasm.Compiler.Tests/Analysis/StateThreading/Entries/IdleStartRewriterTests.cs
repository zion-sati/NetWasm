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
    private const int LetGo = 300;
    private static readonly ImmutableArray<CliValueKind> Locals =
        [CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.ManagedReference, CliValueKind.I4, CliValueKind.ManagedReference];

    private static IdleStartRewriter Rewriter() => new(Graphs, new IdleStartPlanner(Stacks(), [new NullHandlerReader()], new BusyLocalAnalyzer(), Quiet, new Boxes()), Writer());

    private static IntegerCode Divides(IntegerCode code, int argument) => code.Ld(1).Arg(argument).Op(CilOperation.Divide).Op(CilOperation.Pop);

    private static CilExceptionRegion Caught(IntegerCode code, string end) => Region(CilExceptionRegionKind.Catch, code, "try", "catch", end) with
    {
        CatchType = new EntityKey(new AssemblyIdentity("fixture"), 0x02000003),
    };

    private static IntegerCode Clears(IntegerCode code, int local) => code.Op(CilOperation.LoadLocalAddress, local)
        .Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference)));

    private static void AssertRunsAlike(CilMethodBody body, CilMethodBody written)
    {
        for (var a = -1; a < 4; a++)
        {
            for (var b = -1; b < 4; b++)
            {
                for (var c = -1; c < 4; c++)
                {
                    foreach (var source in new[] { 0, 7 }) Assert.Equal(IntegerCode.Run(body, a, b, c, [0, source]), IntegerCode.Run(written, a, b, c, [0, source]));
                }
            }
        }
    }

    // (held as IDisposable)?.Dispose(), as C# writes it, and what else a handler may do with the object cast or tested.
    private static IntegerCode DisposesAs(IntegerCode code, string why)
    {
        code.Load(Held);
        if (why != "as itself, with a dup") code.Op(CilOperation.IsInstance, new CilOperand.TypeIdentity(CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference)));
        return why switch
        {
            "as a local" => code.Store(Other).Load(Other).Go(CilOperation.BranchIfFalse, "handled").Add(Log, 1000),
            "as a local tested the other way" => code.Store(Other).Load(Other).Go(CilOperation.BranchIfTrue, "handled").Add(Log, 1000),
            "as a number" => code.Op(CilOperation.Pop).Load(Held).Go(CilOperation.BranchIfFalse, "one").Add(Log, 1)
                .Label("one").Ld(1).Go(CilOperation.BranchIfFalse, "handled").Add(Log, 1000),
            "as what it cleared" => Clears(code.Op(CilOperation.Pop), Other).Load(Other)
                .Op(CilOperation.IsInstance, new CilOperand.TypeIdentity(CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference))).Op(CilOperation.Pop).Load(Held).Go(CilOperation.BranchIfFalse, "handled").Add(Log, 1000),
            "as what goes back" => code.Go(CilOperation.BranchIfFalse, "handler").Add(Log, 1000),
            "as what branches back" => code.Op(CilOperation.Pop).Go(CilOperation.Branch, "handler"),
            _ => code.Op(CilOperation.Duplicate).Go(CilOperation.BranchIfTrue, "dispose").Op(CilOperation.Pop).Go(CilOperation.Branch, "handled")
                .Label("dispose").Op(CilOperation.Pop).Add(Log, 1000),
        };
    }

    // Gets what it holds in one of two ways, the first of which throws where b is 0, then counts to a, throwing at element c.
    // The handler disposes what is held.
    private static CilMethodBody Loop(CilExceptionRegionKind kind, string why = "")
    {
        var code = new IntegerCode().Op(CilOperation.Nop);
        if (why.StartsWith("clears", StringComparison.Ordinal)) Clears(code, Other);
        if (why.StartsWith("something held before", StringComparison.Ordinal)) code.Load(Source).Store(Held);
        else if (why != "nothing stored before") code.Op(CilOperation.LoadNull).Store(Held);
        if (why == "clears what is read before it") code.Load(Other).Op(CilOperation.Pop);
        if (why == "a protected block ahead of it")
        {
            code.Label("inner").Go(CilOperation.Leave, "after inner").Label("inner finally").Op(CilOperation.EndFinally).Label("after inner");
        }
        code.Op(CilOperation.Nop).Label("try");
        if (why.EndsWith("leaves at the start", StringComparison.Ordinal))
        {
            code.Arg(2).Go(CilOperation.BranchIfTrue, "stays").Add(Log, 40).Go(CilOperation.Leave, "end").Label("stays");
        }
        if (why != "something held before its only way") code.Arg(0).Go(CilOperation.BranchIfFalse, "other");
        if (why == "a protected block in it")
        {
            code.Label("inner").Go(CilOperation.Leave, "after inner").Label("inner finally").Op(CilOperation.EndFinally).Label("after inner");
        }
        Divides(code.Label("first"), 1).Add(Log, 1);
        if (why == "null stored again") code.Op(CilOperation.LoadNull).Store(Held);
        if (why == "a value waits") code.Ld(5);
        if (why == "one store of two values") code.Load(Source).Go(CilOperation.Branch, "store");
        else if (why != "never stored") code.Load(why is "makes no box" or "makes its box in the loop" ? Other : Source).Store(Held);
        if (why == "throws after the store") Divides(code, 2);
        if (why == "leaves after the store") code.Go(CilOperation.Leave, "end");
        else if (why != "one store of two values") code.Go(CilOperation.Branch, why == "a value waits" ? "waited" : "test");
        code.Label("other").Add(Log, 2);
        if (why == "a value waits") code.Ld(5);
        if (why == "one store of two values") code.Load(Source).Label("store").Store(Held);
        else if (why != "never stored") code.Load(why is "makes no box" or "makes its box in the loop" ? Other : Source).Store(Held);
        code.Go(CilOperation.Branch, why switch { "a value waits" => "waited", "two ways on" => "next", _ => "test" });
        if (why == "a value waits") code.Label("waited").Op(CilOperation.Pop).Go(CilOperation.Branch, "test");
        if (why == "code nothing leads to") code.Label("dead").Add(Log, 90);
        code.Label("next");
        if (why == "makes its box in the loop") code.Load(Source).Op(CilOperation.Pop);
        code.Add(Log, 10).Ld(1).Load(Element).Arg(2).Op(CilOperation.Subtract).Op(CilOperation.Divide).Op(CilOperation.Pop)
            .Load(Element).Ld(1).Op(CilOperation.Add).Store(Element);
        if (why == "goes back to it") code.Load(Element).Ld(5).Go(CilOperation.BranchIfGreaterThanSigned, "first");
        if (why == "starts again") code.Load(Element).Ld(5).Go(CilOperation.BranchIfGreaterThanSigned, "try");
        if (why == "a protected block after it")
        {
            Divides(code.Label("inner"), 1).Go(CilOperation.Leave, "after inner").Label("inner finally").Add(Log, 100_000).Op(CilOperation.EndFinally).Label("after inner");
        }
        code.Label("test").Load(Element).Arg(0).Go(CilOperation.BranchIfLessThanSigned, "next");
        if (why == "lets go after the loop") code.Op(CilOperation.LoadNull).Store(Held).Go(CilOperation.Branch, "let go").Label("let go").Add(Log, LetGo);
        code.Go(CilOperation.Leave, "end").Label("handler");
        if (why == "the handler does more") code.Add(Log, 5000);
        if (why == "tests what it cleared") code.Op(CilOperation.LoadNull).Store(Held);
        if (why.StartsWith("as ", StringComparison.Ordinal)) DisposesAs(code, why);
        else if (why != "the handler tests nothing")
        {
            code.Load(Held).Go(why == "tests the opposite" ? CilOperation.BranchIfTrue : CilOperation.BranchIfFalse, "handled").Add(Log, 1000);
        }
        if (why == "the handler holds something else") code.Load(Source).Store(Held);
        code.Label("handled").Op(CilOperation.Nop);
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
        if (why == "a filter after it")
        {
            code.Op(CilOperation.Nop).Label("filtered").Go(CilOperation.Leave, "after filtered").Label("filter").Op(CilOperation.Pop).Ld(0).Op(CilOperation.EndFilter)
                .Label("filter handler").Op(CilOperation.Pop).Go(CilOperation.Leave, "after filtered").Label("after filtered");
        }
        if (why == "clears what is used after it") code.Op(CilOperation.LoadLocalAddress, Other).Op(CilOperation.Pop);
        if (why == "clears where the method catches") code.Go(CilOperation.Leave, "caught").Label("catch").Op(CilOperation.Pop).Go(CilOperation.Leave, "caught").Label("caught");
        return code.Load(Log).Op(CilOperation.Return).Body(Locals, code =>
        [
            .. why.StartsWith("a protected block", StringComparison.Ordinal)
                ? new[] { Region(CilExceptionRegionKind.Finally, code, "inner", "inner finally", "after inner") } : [],
            .. why == "a filter after it"
                ? new[] { Region(CilExceptionRegionKind.Filter, code, "filtered", "filter handler", "after filtered") with { TryLength = code["filter"] - code["filtered"], FilterOffset = code["filter"] } } : [],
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
    [InlineData(CilExceptionRegionKind.Finally, "a protected block ahead of it")]
    [InlineData(CilExceptionRegionKind.Finally, "code nothing leads to")]
    [InlineData(CilExceptionRegionKind.Finally, "a filter after it")]
    [InlineData(CilExceptionRegionKind.Finally, "as itself, with a dup")]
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
        AssertRunsAlike(body, written);
    }

    // Out of the block, the code after the loop would be a way on from it.
    [Theory]
    [InlineData(CilExceptionRegionKind.Fault)]
    [InlineData(CilExceptionRegionKind.Finally)]
    public void CodeAfterTheLoopStaysInTheBlock(CilExceptionRegionKind kind)
    {
        var body = Loop(kind, "lets go after the loop");
        IntegerCode.Validate(body);

        var written = Rewriter().Rewrite(body);

        IntegerCode.Validate(written);
        var region = Assert.Single(written.ExceptionRegions);
        Assert.True(region.TryLength < body.ExceptionRegions[0].TryLength);
        var after = Assert.Single(written.Instructions, static instruction => instruction.Operand is CilOperand.ConstantI4 { Value: LetGo });
        Assert.InRange(after.Offset, region.TryOffset, region.TryOffset + region.TryLength - 1);
        AssertRunsAlike(body, written);
    }

    // The handler may do something for code before the store, or after it, or the two cannot be told apart.
    [Theory]
    [InlineData("something held before")]
    [InlineData("something held before its only way")]
    [InlineData("nothing stored before")]
    [InlineData("never stored")]
    [InlineData("makes no box")]
    [InlineData("makes its box in the loop")]
    [InlineData("throws after the store")]
    [InlineData("leaves after the store")]
    [InlineData("two ways on")]
    [InlineData("a value waits")]
    [InlineData("goes back to it")]
    [InlineData("starts again")]
    [InlineData("a protected block in it")]
    [InlineData("the handler does more")]
    [InlineData("the handler tests nothing")]
    [InlineData("the handler holds something else")]
    [InlineData("tests what it cleared")]
    [InlineData("tests the opposite")]
    [InlineData("the null leads to code")]
    [InlineData("as a local tested the other way")]
    [InlineData("as a number")]
    [InlineData("as what it cleared")]
    [InlineData("as what goes back")]
    [InlineData("as what branches back")]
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

    // Gets something in a loop, lets go of it there and gets the next, as an iterator over a collection of collections does. It
    // throws at element c while it holds something, at element b while it holds nothing.
    private static CilMethodBody Repeated(string why = "")
    {
        var code = new IntegerCode().Op(CilOperation.LoadNull).Store(Held);
        if (why == "two are tested") code.Op(CilOperation.LoadNull).Store(Other);
        code.Label("try").Go(CilOperation.Branch, "test").Label("next").Add(Log, 1);
        Divided(code, 1);
        code.Load(Source).Store(Held).Go(CilOperation.Branch, "held").Label("held").Add(Log, 10);
        Divided(code, 2);
        if (why == "clears, and ends where it holds") code.Load(Element).Arg(0).Go(CilOperation.BranchIfLessThanSigned, "on").Go(CilOperation.Leave, "end").Label("on");
        if (why == "two are tested") code.Load(Source).Store(Other).Add(Log, 3).Op(CilOperation.LoadNull).Store(Other);
        if (why.StartsWith("clears", StringComparison.Ordinal) && why != "clears what nothing reads") code.Load(Other).Op(CilOperation.Pop);
        code.Op(CilOperation.LoadNull).Store(Held).Go(CilOperation.Branch, "apart").Label("apart").Add(Log, 100).Load(Element).Ld(1).Op(CilOperation.Add).Store(Element)
            .Label("test");
        if (why == "clears, and ends where it holds") code.Go(CilOperation.Branch, "next");
        else code.Load(Element).Arg(0).Go(CilOperation.BranchIfLessThanSigned, "next").Go(CilOperation.Leave, "end");
        code.Label("handler");
        if (why == "two are tested") code.Load(Other).Go(CilOperation.BranchIfFalse, "first").Add(Log, 50_000).Label("first");
        // Nothing is left to dispose of here, as where the object behind the local is gone.
        if (why == "a test of nothing") code.Load(Source).Go(CilOperation.BranchIfFalse, "first").Label("first");
        code.Load(Held).Go(CilOperation.BranchIfFalse, "handled").Add(Log, 1000).Label("handled");
        if (why.StartsWith("clears", StringComparison.Ordinal)) code.Op(CilOperation.LoadNull).Store(Other);
        return code.Op(CilOperation.EndFinally).Label("end").Load(Log).Op(CilOperation.Return)
            .Body(Locals, static code => [Region(CilExceptionRegionKind.Finally, code, "try", "handler", "end")]) with
        { InitializesLocals = true };

        static IntegerCode Divided(IntegerCode code, int argument) =>
            code.Ld(1).Load(Element).Arg(argument).Op(CilOperation.Subtract).Op(CilOperation.Divide).Op(CilOperation.Pop);
    }

    // The block is left where nothing is held, and entered again for the next.
    [Theory]
    [InlineData("")]
    [InlineData("two are tested")]
    [InlineData("a test of nothing")]
    [InlineData("clears what nothing reads")]
    public void ABlockInALoopHoldsOnlyWhatNeedsIt(string why)
    {
        var body = Repeated(why);
        IntegerCode.Validate(body);

        var written = Rewriter().Rewrite(body);

        IntegerCode.Validate(written);
        var region = Assert.Single(written.ExceptionRegions);
        Assert.True(region.TryLength < body.ExceptionRegions[0].TryLength);
        AssertRunsAlike(body, written);
    }

    // Code outside the block could read what the handler clears when the block is entered again.
    [Theory]
    [InlineData("clears")]
    [InlineData("clears, and ends where it holds")]
    public void ABlockInALoopThatClearsStays(string why)
    {
        var body = Repeated(why);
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

    // The runner makes no objects to cast, so only the block's place is looked at.
    [Theory]
    [InlineData("as IDisposable")]
    [InlineData("as a local")]
    public void AHandlerMayTestWhatItHoldsAsAnotherType(string why)
    {
        var body = Loop(CilExceptionRegionKind.Finally, why);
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

    // Reading a handler looks through the whole method, so a method with many protected blocks asks only about some.
    [Theory]
    [InlineData("", 1)]
    [InlineData("makes no box", 0)]
    public void OnlyTheHandlerOfABlockThatMakesAnObjectIsRead(string why, int expected)
    {
        var handlers = new CountedHandlers();

        Assert.Null(new IdleStartPlanner(Stacks(), [handlers], new BusyLocalAnalyzer(), Quiet, new Boxes()).Plan(Graphs.Build(Loop(CilExceptionRegionKind.Finally, why))));

        Assert.Equal(expected, handlers.Read);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var planner = new IdleStartPlanner(Stacks(), [new NullHandlerReader()], new BusyLocalAnalyzer(), Quiet, new Boxes());
        Assert.Throws<ArgumentNullException>(() => new IdleStartPlanner(null!, [], new BusyLocalAnalyzer(), Quiet, new Boxes()));
        Assert.Throws<ArgumentNullException>(() => new IdleStartPlanner(Stacks(), null!, new BusyLocalAnalyzer(), Quiet, new Boxes()));
        Assert.Throws<ArgumentNullException>(() => new IdleStartPlanner(Stacks(), [], null!, Quiet, new Boxes()));
        Assert.Throws<ArgumentNullException>(() => new IdleStartPlanner(Stacks(), [], new BusyLocalAnalyzer(), null!, new Boxes()));
        Assert.Throws<ArgumentNullException>(() => new IdleStartPlanner(Stacks(), [], new BusyLocalAnalyzer(), Quiet, null!));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(null!));
        Assert.Throws<ArgumentNullException>(() => new IdleStartRewriter(null!, planner, Writer()));
        Assert.Throws<ArgumentNullException>(() => new IdleStartRewriter(Graphs, null!, Writer()));
        Assert.Throws<ArgumentNullException>(() => new IdleStartRewriter(Graphs, planner, null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }

    private sealed class CountedHandlers : IIdleHandlerReader
    {
        public int Read { get; private set; }

        IdleHandler? IIdleHandlerReader.Read(ControlFlowGraph graph, CilExceptionRegion region)
        {
            Read++;
            return null;
        }
    }

    // The runner makes no objects, so a load of the source stands for a box.
    private sealed class Boxes : IReplaceableObjectTypeReader
    {
        public CliTypeIdentity? Read(CilInstruction instruction) =>
            instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: Source } } ? KnownArguments.KnownArgumentTestKit.Point : null;
    }
}
