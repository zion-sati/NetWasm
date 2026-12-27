// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.StateThreading;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading;

// A state that a handler or a filter uses.
public sealed class HandledStateTests
{
    private static readonly HandlerCodeReader Handlers = new();
    private static readonly HandledLocalFinder Handled = new(Handlers);
    private static readonly StoredStateRunner Runner = new(new SlotAccessReader(), new StateNumberWriter());

    // Local 0 is used outside, 1 by the filter, 2 by its handler, 3 by a finally in that handler, and 4 between the two.
    private static CilMethodBody Body() => new IntegerCode()
        .Load(0).Op(CilOperation.Pop).Label("try").Go(CilOperation.Leave, "after")
        .Label("filter").Store(1).Ld(1).Op(CilOperation.EndFilter)
        .Label("handler").Store(2).Label("inner").Go(CilOperation.Leave, "left")
        .Label("finally").Load(3).Op(CilOperation.Pop).Op(CilOperation.EndFinally).Label("left").Op(CilOperation.Nop).Go(CilOperation.Leave, "after")
        .Label("after").Load(4).Op(CilOperation.Pop).Label("second").Go(CilOperation.Leave, "end")
        .Label("second finally").Op(CilOperation.EndFinally).Label("end").Ld(0).Op(CilOperation.Return)
        .Body([.. Enumerable.Repeat(CliValueKind.I4, 5)], static code =>
        [
            Region(CilExceptionRegionKind.Finally, code, "inner", "finally", "left"),
            Region(CilExceptionRegionKind.Filter, code, "try", "handler", "after") with
            {
                TryLength = 1, FilterOffset = code["filter"],
            },
            Region(CilExceptionRegionKind.Finally, code, "second", "second finally", "end"),
        ]);

    private static CilExceptionRegion Region(CilExceptionRegionKind kind, IntegerCode code, string start, string handler, string end) =>
        new(kind, code[start], code[handler] - code[start], code[handler], code[end] - code[handler], null, null);

    [Fact]
    public void AHandlersCodeRunsFromItsFilterToItsEnd()
    {
        var body = Body();

        var inside = Handlers.Read(body, body.Instructions.Select(static instruction => instruction.Offset));

        Assert.Equal("   xxxxxxxxxx   x  ", string.Concat(inside.Select(static inside => inside ? 'x' : ' ')));
        Assert.Equal([1, 2, 3], Handled.Find(body).Order());
        Assert.Empty(new NoHandledLocals().Find(body));
    }

    // The state is lost in the handlers, and by a block that leaves through a finally: the leave from the catch handler's
    // inner block is in a handler anyway, the last one is not.
    [Fact]
    public void AStateIsLostInAHandlerAndThroughAFinally()
    {
        var graph = StateMachines.Graph(Body());
        var reader = new StateThreadedMethodReader(new SwitchCaseReader(), Handled, new CountingStoreFinder());

        var method = reader.Read(graph, [1, 4]);
        var lost = new LostStateFinder(Handlers).Find(method);

        Assert.Equal([1], method.Stored);
        Assert.Equal([1, 4], method.Locals.AsEnumerable());
        Assert.Equal(graph.Blocks.Where(static block => block.StartOffset is >= 3 and < 13 or 15 or 16).Select(static block => block.Index),
            graph.Blocks.Select(static block => block.Index).Where(block => lost[block]));
        Assert.DoesNotContain(true, new LostStateFinder(Handlers).Find(reader.Read(graph, [0, 4])));
    }

    private static StateWalk Walk(int? value, params int?[] stack) =>
        new([7, 5], new StatePoint(0, [2, value], [.. stack])) { Stored = [5] };

    private static CilInstruction Access(CilOperation operation, int local) => new(0, 1, operation, new CilOperand.Index(local));

    [Fact]
    public void AStoreStaysAndIsKnownAfter()
    {
        var walk = Walk(value: 1);
        new StateNumberWriter().Write(walk, Access(CilOperation.LoadInt32, 0), 3, fromState: false);

        Assert.True(Runner.Run(walk, Access(CilOperation.StoreLocal, 5)));

        Assert.Equal([2, 3], walk.Values);
        Assert.Equal([CilOperation.LoadInt32, CilOperation.StoreLocal], walk.Kept.Select(static kept => kept!.Operation));
    }

    [Fact]
    public void AStoreOfAnUnknownNumberStaysAndIsUnknownAfter()
    {
        var walk = Walk(1, stack: [null]);

        Assert.True(Runner.Run(walk, Access(CilOperation.StoreLocal, 5)));

        Assert.Equal([2, null], walk.Values);
        Assert.Single(walk.Kept);
    }

    // One that counts on from a known number: what it stores is not known after, or each turn of the loop would be a path.
    [Fact]
    public void AStoreThatCountsIsUnknownAfter()
    {
        var walk = new StateWalk([7, 5], new StatePoint(0, [2, 1], [])) { Stored = [5], Counting = [0] };
        new StateNumberWriter().Write(walk, Access(CilOperation.LoadInt32, 0), 3, fromState: false);

        Assert.True(Runner.Run(walk, Access(CilOperation.StoreLocal, 5)));

        Assert.Equal([2, null], walk.Values);
        Assert.Equal([CilOperation.LoadInt32, CilOperation.StoreLocal], walk.Kept.Select(static kept => kept!.Operation));
    }

    // Where one of the locals counts they all keep their stores, and a count of another local changes nothing.
    [Theory]
    [InlineData(0, new[] { 0, 1 })]
    [InlineData(2, new int[0])]
    public void TheStoresOfAStateThatCountsStay(int counted, int[] stored)
    {
        var body = new IntegerCode().Ld(4).Store(0).Load(counted).Ld(1).Op(CilOperation.Add).Store(counted).Load(1).Op(CilOperation.Return).Zeroed();

        var method = new StateThreadedMethodReader(new SwitchCaseReader(), new NoHandledLocals(), new CountingStoreFinder())
            .Read(StateMachines.Graph(body), [0, 1]);

        Assert.Equal(stored, method.Stored.Order());
        Assert.Equal([5], method.Counting);
    }

    // Nothing pushed the number, so there is nothing to store.
    [Fact]
    public void AStoreOfANumberOnlyThePathKnowsEndsTheWalk() =>
        Assert.False(Runner.Run(Walk(1, stack: [4]), Access(CilOperation.StoreLocal, 5)));

    [Fact]
    public void ALoadIsTheNumberWhereItIsKnown()
    {
        var walk = Walk(value: 6);

        Assert.True(Runner.Run(walk, Access(CilOperation.LoadLocal, 5)));

        Assert.Equal(new CilOperand.ConstantI4(6), Assert.Single(walk.Kept)!.Operand);
        Assert.Equal(new StateValue(6, FromState: true, Pushed: 0), Assert.Single(walk.Stack));
    }

    [Fact]
    public void ALoadStaysWhereItIsNotKnown()
    {
        var walk = Walk(value: null);
        var load = Access(CilOperation.LoadLocal, 5);

        Assert.True(Runner.Run(walk, load));

        Assert.Same(load, Assert.Single(walk.Kept));
        Assert.Equal(new StateValue(null, FromState: false, Pushed: null), Assert.Single(walk.Stack));
    }

    // Another state local, any other local, an argument, and what is no access.
    [Fact]
    public void OtherInstructionsAreAnotherRunners()
    {
        var walk = Walk(value: 1);

        foreach (var instruction in new[]
        {
            Access(CilOperation.LoadLocal, 7), Access(CilOperation.StoreLocal, 6), Access(CilOperation.LoadArgument, 5), new CilInstruction(0, 1, CilOperation.Add, new CilOperand.None()),
        })
        {
            Assert.Null(Runner.Run(walk, instruction));
        }
        Assert.Empty(walk.Kept);
    }

    // Threaded with its handler's local left in, the machine loses its tests; its finally reads what was stored last. After
    // the finally, which stores another number, the state is tested still.
    [Fact]
    public void AStateIsUnknownAfterAFinallyThatStoresIt()
    {
        var body = new IntegerCode().Ld(1).Store(0).Label("try").Load(0).Go(CilOperation.BranchIfFalse, "zero").Ld(2).Store(0).Go(CilOperation.Leave, "out")
            .Label("zero").Ld(3).Store(0).Go(CilOperation.Leave, "out")
            .Label("finally").Load(0).Arg(0).Op(CilOperation.Add).Store(1).Load(1).Go(CilOperation.BranchIfTrue, "set").Go(CilOperation.Branch, "stays")
            .Label("set").Ld(0).Store(0).Label("stays").Op(CilOperation.EndFinally)
            .Label("out").Load(0).Go(CilOperation.BranchIfFalse, "none").Load(1).Op(CilOperation.Return).Label("none").Ld(100).Op(CilOperation.Return)
            .Body([CliValueKind.I4, CliValueKind.I4], static code => [Region(CilExceptionRegionKind.Finally, code, "try", "finally", "out")]) with
        {
            InitializesLocals = true,
        };
        IntegerCode.Validate(body);

        var threaded = StateMachines.Threader(leftOut: new NoHandledLocals()).Rewrite(body);

        IntegerCode.Validate(threaded);
        for (var a = -4; a < 4; a++) Assert.Equal(IntegerCode.Run(body, a, 0, 0), IntegerCode.Run(threaded, a, 0, 0));
        Assert.Equal(2, threaded.Instructions.Count(static instruction => instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: 0 } }));
        Assert.Same(body, StateMachines.Threader().Rewrite(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => Handlers.Read(null!, []));
        Assert.Throws<ArgumentNullException>(() => Handlers.Read(Body(), null!));
        Assert.Throws<ArgumentNullException>(() => new HandledLocalFinder(null!));
        Assert.Throws<ArgumentNullException>(() => Handled.Find(null!));
        Assert.Throws<ArgumentNullException>(() => new LostStateFinder(null!));
        Assert.Throws<ArgumentNullException>(() => new LostStateFinder(Handlers).Find(null!));
        Assert.Throws<ArgumentNullException>(() => new StateThreadedMethodReader(null!, Handled, new CountingStoreFinder()));
        Assert.Throws<ArgumentNullException>(() => new StateThreadedMethodReader(new SwitchCaseReader(), null!, new CountingStoreFinder()));
        Assert.Throws<ArgumentNullException>(() => new StateThreadedMethodReader(new SwitchCaseReader(), Handled, null!));
        Assert.Throws<ArgumentNullException>(() => new StateThreadedMethodReader(new SwitchCaseReader(), Handled, new CountingStoreFinder()).Read(null!, []));
        Assert.Throws<ArgumentNullException>(() => new StoredStateRunner(null!, new StateNumberWriter()));
        Assert.Throws<ArgumentNullException>(() => new StoredStateRunner(new SlotAccessReader(), null!));
        Assert.Throws<ArgumentNullException>(() => Runner.Run(null!, Access(CilOperation.LoadLocal, 5)));
    }
}
