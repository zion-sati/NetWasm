// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.StateThreading;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading;

// A state that counts through a few numbers, as Concat's goes from one sequence to the next. Every threaded body runs
// against the original.
public sealed class CountedStateThreaderTests
{
    private const int State = 0;
    private const int Source = 1;
    private const int Index = 2;
    private const int Sum = 3;

    // For each source up to the last: a loop over its elements, whose sum depends on the source, the element and their order.
    private static CilMethodBody Concat(int last) => new IntegerCode()
        .Ld(1).Store(State).Go(CilOperation.Branch, "elements")
        .Label("next").Load(State).Ld(1).Op(CilOperation.Add).Store(State).Ld(0).Store(Index)
        .Load(State).Ld(-1).Op(CilOperation.Add).Ld(1).Op(CilOperation.Subtract).Store(Source)
        .Load(Source).Ld(last - 1).Go(CilOperation.BranchIfEqual, "done")
        .Label("elements").Load(Index).Arg(0).Go(CilOperation.BranchIfGreaterThanOrEqualSigned, "next")
        .Load(Sum).Load(Sum).Op(CilOperation.Add).Load(State).Op(CilOperation.Add).Load(Index).Op(CilOperation.Add).Store(Sum)
        .Load(Index).Ld(1).Op(CilOperation.Add).Store(Index).Go(CilOperation.Branch, "elements")
        .Label("done").Load(Sum).Op(CilOperation.Return).Zeroed(locals: 4);

    private static LocalStateThreader Threader() => LocalStateThreaderFactory.CreateForCounts(new ControlFlowGraphBuilderFactory().Create(),
        new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()), OperandCalledMethodResolver.Instance, 400, new NoHandledLocals(), new StateCountingStoreFinder(new CountingStoreFinder()));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public void EachNumberOfAFewIsAStateOfItsOwn(int last)
    {
        var body = Concat(last);

        var threaded = Threader().Rewrite(body);

        Assert.False(StateMachines.Uses(threaded, State));
        Assert.False(StateMachines.Uses(threaded, Source));
        for (var length = 0; length < 4; length++) Assert.Equal(IntegerCode.Run(body, length, 0, 0), IntegerCode.Run(threaded, length, 0, 0));
    }

    [Fact]
    public void AStateThatCountsFartherStays()
    {
        var body = Concat(5);

        Assert.Same(body, Threader().Rewrite(body));
    }
}
