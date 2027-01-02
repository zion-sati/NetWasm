// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.LocalValues;
using NetWasm.Compiler.Analysis.StateThreading;
using NetWasm.Compiler.Analysis.StateThreading.Entries;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading.Entries;

using static SequenceMachines;

public sealed class StateHandlerReaderTests
{
    private const int Held = 2;
    private const int Source = 3;
    private const int Copy = 4;
    private static readonly ImmutableArray<CliValueKind> Locals =
        [CliValueKind.I4, CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.ManagedReference, CliValueKind.I4];

    private static StateHandlerReader Reader() => new(new StateOperationEvaluator(new IntegerComparisonOperationDecider()));

    // Gets what it holds, which throws where b is 0, then counts to a and throws at element c. The state is -1 until it holds
    // something and -3 from then on, and the handler counts itself for -3.
    private static CilMethodBody Loop(Action<IntegerCode> handler, bool isAddressTaken = false)
    {
        var code = new IntegerCode().Op(CilOperation.Nop).Ld(-1).Store(State).Op(CilOperation.Nop).Label("try")
            .Arg(0).Go(CilOperation.BranchIfFalse, "other").Ld(-1).Store(State).Ld(1).Arg(1).Op(CilOperation.Divide).Op(CilOperation.Pop)
            .Load(Source).Store(Held).Go(CilOperation.Branch, "held")
            .Label("other").Load(Source).Store(Held).Label("held").Ld(-3).Store(State).Go(CilOperation.Branch, "test")
            .Label("next").Ld(1).Load(Log).Arg(2).Op(CilOperation.Subtract).Op(CilOperation.Divide).Op(CilOperation.Pop).Add(Log, 1)
            .Label("test").Load(Log).Arg(0).Go(CilOperation.BranchIfLessThanSigned, "next").Go(CilOperation.Leave, "end").Label("handler");
        handler(code);
        code.Label("end");
        if (isAddressTaken) code.Go(CilOperation.Branch, "last").Op(CilOperation.LoadLocalAddress, State).Op(CilOperation.Pop).Label("last");
        return code.Load(Log).Op(CilOperation.Return).Body(Locals, static code => [Region(CilExceptionRegionKind.Finally, code, "try", "handler", "end")]) with
        {
            InitializesLocals = true,
        };
    }

    private static IntegerCode Counts(IntegerCode code) => code.Add(Log, 1000).Label("handled").Op(CilOperation.Nop).Op(CilOperation.EndFinally);

    // As an iterator's is, `if (state == -3 || state == 1)`, in the forms compilers write it.
    private static Action<IntegerCode> Handler(string form) => form switch
    {
        "a branch" => static code => Counts(code.Load(State).Ld(-3).Go(CilOperation.BranchIfNotEqual, "handled")),
        "two branches" => static code => Counts(code.Load(State).Ld(-3).Go(CilOperation.BranchIfEqual, "counts").Load(State).Ld(1)
            .Go(CilOperation.BranchIfNotEqual, "handled").Label("counts")),
        "a value" => static code => Counts(code.Load(State).Ld(-3).Op(CilOperation.CompareEqual).Go(CilOperation.BranchIfFalse, "handled")),
        "values together" => static code => Counts(code.Load(State).Ld(-3).Op(CilOperation.CompareEqual).Ld(0).Op(CilOperation.CompareEqual)
            .Load(State).Ld(1).Op(CilOperation.CompareEqual).Ld(0).Op(CilOperation.CompareEqual).Op(CilOperation.BitwiseAnd)
            .Go(CilOperation.BranchIfTrue, "handled")),
        "a jump to the end" => static code => Counts(code.Load(State).Ld(-3).Go(CilOperation.BranchIfEqual, "counts").Go(CilOperation.Branch, "handled").Label("counts")),
        // As in a Dispose with a switch on it that is inlined.
        "a copy" => static code => Counts(code.Load(State).Store(Copy).Load(Copy).Ld(-3).Go(CilOperation.BranchIfEqual, "counts").Load(Copy).Ld(1)
            .Go(CilOperation.BranchIfNotEqual, "handled").Label("counts")),
        _ => throw new ArgumentOutOfRangeException(nameof(form)),
    };

    public static TheoryData<string> Forms => ["a branch", "two branches", "a value", "values together", "a jump to the end", "a copy"];

    private static ControlFlowGraph Graph(CilMethodBody body)
    {
        IntegerCode.Validate(body);
        return Graphs.Build(body);
    }

    private static IdleHandler? Read(CilMethodBody body) => Reader().Read(Graph(body), body.ExceptionRegions[0]);

    // The two stores of -1, and not the one of -3.
    [Theory]
    [MemberData(nameof(Forms))]
    public void AStateTheHandlerOnlyTestsMakesItIdle(string form)
    {
        var body = Loop(Handler(form));

        var handler = Read(body)!.Value;

        Assert.Equal(State, Assert.Single(handler.Locals));
        Assert.False(handler.Clears);
        var stores = body.Instructions.Where((instruction, index) => index > 0 && instruction is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: State } } &&
            body.Instructions[index - 1].Operand is CilOperand.ConstantI4 { Value: -1 }).Select(static store => store.Offset).ToArray();
        Assert.Equal(2, stores.Length);
        Assert.Equal(stores, handler.IdleStores.Order());
    }

    // What runs before there is something to dispose goes out of the block, and the method does what it did.
    [Theory]
    [MemberData(nameof(Forms))]
    public void TheBlockStartsOnceTheStateSaysSo(string form)
    {
        var body = Loop(Handler(form));

        var written = new IdleStartRewriter(Graphs, new IdleStartPlanner(Stacks(), [new NullHandlerReader(), Reader()], new BusyLocalAnalyzer(), Quiet, new Boxes()), Writer()).Rewrite(body);

        IntegerCode.Validate(written);
        var region = Assert.Single(written.ExceptionRegions);
        Assert.All(written.Instructions.Where(static instruction => instruction is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: Held } }),
            store => Assert.True(store.Offset < region.TryOffset));
        for (var a = -1; a < 4; a++)
        {
            for (var b = 0; b < 2; b++)
            {
                for (var c = -1; c < 4; c++) Assert.Equal(IntegerCode.Run(body, a, b, c), IntegerCode.Run(written, a, b, c));
            }
        }
    }

    [Fact]
    public void OnlyTheStoresOfAnIdleStateAreTaken()
    {
        var body = Loop(static code => Counts(code.Load(State).Ld(-1).Go(CilOperation.BranchIfNotEqual, "handled")));

        var store = Assert.Single(Read(body)!.Value.IdleStores);

        Assert.Equal(new CilOperand.ConstantI4(-3), body.Instructions[body.Instructions.ToList().FindIndex(instruction => instruction.Offset == store) - 1].Operand);
    }

    [Theory]
    [InlineData("counts first")]
    [InlineData("counts for every state")]
    [InlineData("asks for another local")]
    [InlineData("computes what is not known")]
    [InlineData("goes back")]
    [InlineData("tests a copy others read")]
    [InlineData("tests a copy before it is made")]
    [InlineData("its address is taken")]
    public void AnyOtherHandlerIsNot(string why) => Assert.Null(Read(Loop(why switch
    {
        "counts first" => static code => Handler("a branch")(code.Add(Log, 1)),
        "counts for every state" => static code => code.Load(State).Op(CilOperation.Pop).Add(Log, 1000).Op(CilOperation.EndFinally),
        "asks for another local" => static code => Counts(code.Load(State).Load(Log).Go(CilOperation.BranchIfEqual, "handled")),
        "computes what is not known" => static code => Counts(code.Load(State).Ld(5).Op(CilOperation.Remainder).Go(CilOperation.BranchIfTrue, "handled")),
        "goes back" => static code => Counts(code.Label("again").Load(State).Ld(-1).Go(CilOperation.BranchIfEqual, "again")),
        "tests a copy others read" => static code => Counts(code.Load(State).Store(Log).Load(Log).Ld(-3).Go(CilOperation.BranchIfNotEqual, "handled")),
        "tests a copy before it is made" => static code => Counts(code.Load(State).Load(Copy).Go(CilOperation.BranchIfEqual, "handled").Load(State).Store(Copy)),
        _ => Handler("a branch"),
    }, why == "its address is taken")));

    // The number has to be there to see.
    [Fact]
    public void AStateThatIsNoConstantIsNotRead()
    {
        var code = new IntegerCode().Arg(0).Store(State).Label("try").Go(CilOperation.Leave, "end").Label("handler");
        Handler("a branch")(code);
        Assert.Null(Read(code.Label("end").Load(Log).Op(CilOperation.Return).Body(Locals, static code => [Region(CilExceptionRegionKind.Finally, code, "try", "handler", "end")])));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var body = Loop(Handler("a branch"));
        Assert.Throws<ArgumentNullException>(() => new StateHandlerReader(null!));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!, body.ExceptionRegions[0]));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(Graphs.Build(body), null!));
        Assert.Throws<ArgumentNullException>(() => new NullHandlerReader().Read(null!, body.ExceptionRegions[0]));
        Assert.Throws<ArgumentNullException>(() => new NullHandlerReader().Read(Graphs.Build(body), null!));
    }

    // The runner makes no objects, so a load of the source stands for a box.
    private sealed class Boxes : IReplaceableObjectTypeReader
    {
        public CliTypeIdentity? Read(CilInstruction instruction) =>
            instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: Source } } ? KnownArguments.KnownArgumentTestKit.Point : null;
    }
}
