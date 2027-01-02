// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.StateThreading;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading;

// A path that sets the state goes to that state's code itself. Every threaded body runs against the original.
public sealed class LocalStateThreaderTests
{
    private const int State = 0;
    private const int Index = 1;
    private const int Sum = 2;

    // A list iterator read by a loop: MoveNext enters in state 1, sets 2 and goes on returning to 2. One state reaches
    // each block once the switch is gone, so nothing is copied: the loop goes back to the read of the next element.
    private static IntegerCode ListIterator() => new IntegerCode()
        .Ld(1).Store(State).Go(CilOperation.Branch, "next")
        .Label("body").Load(Sum).Load(Index).Op(CilOperation.Add).Store(Sum)
        .Label("next").Load(State).Ld(1).Op(CilOperation.Subtract).Switch("case", "start", "resume")
        .Go(CilOperation.Branch, "done")
        .Label("start").Ld(0).Store(Index).Ld(2).Store(State)
        .Label("resume").Load(Index).Arg(0).Go(CilOperation.BranchIfGreaterThanOrEqualSigned, "done")
        .Load(Index).Ld(1).Op(CilOperation.Add).Store(Index)
        .Load(Index).Arg(1).Op(CilOperation.CompareEqual).Go(CilOperation.BranchIfTrue, "resume")
        .Go(CilOperation.Branch, "body")
        .Label("done").Load(Sum).Op(CilOperation.Return);

    [Fact]
    public void AnIteratorsLoopReturnsToItsStateWithoutACopy()
    {
        var body = ListIterator().Zeroed();

        var threaded = StateMachines.AssertEquivalent(body, growth: 0);

        Assert.False(StateMachines.Uses(threaded, State));
        Assert.Equal(1, threaded.Instructions.Count(static instruction => instruction is
        { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: Sum } }));
        Assert.DoesNotContain(threaded.Instructions, static instruction => instruction.Operation is CilOperation.Duplicate or CilOperation.Pop);
    }

    // What is left of the query a machine came from: nothing reaches it, and nothing keeps its stack in order.
    [Fact]
    public void AMachineBesideATryNothingReachesIsThreaded()
    {
        var body = ListIterator()
            .Label("try").Op(CilOperation.Nop).Go(CilOperation.BranchIfTrue, "try").Go(CilOperation.Leave, "done")
            .Label("finally").Op(CilOperation.Nop).Go(CilOperation.BranchIfFalse, "leave").Op(CilOperation.Nop)
            .Label("leave").Op(CilOperation.EndFinally).Label("end")
            .Go(CilOperation.Branch, "done")
            .Body([.. Enumerable.Repeat(CliValueKind.I4, 3)], code =>
                [new(CilExceptionRegionKind.Finally, code["try"], code["finally"] - code["try"], code["finally"], code["end"] - code["finally"], null, null)])
            with
        { InitializesLocals = true };

        var threaded = StateMachines.AssertEquivalent(body, growth: 0);

        Assert.False(StateMachines.Uses(threaded, State));
        Assert.Empty(threaded.ExceptionRegions);
    }

    // The case, and both ways out of its test, are entered with two values under what they push.
    [Theory]
    [InlineData(CilOperation.BranchIfTrue)]
    [InlineData(CilOperation.BranchIfFalse)]
    [InlineData(CilOperation.BranchIfEqual)]
    [InlineData(CilOperation.BranchIfNotEqual)]
    [InlineData(CilOperation.BranchIfLessThanSigned)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned)]
    [InlineData(CilOperation.BranchIfGreaterThanSigned)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned)]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned)]
    public void ValuesUnderTheStateStayUnderEachBranch(CilOperation branch)
    {
        var code = new IntegerCode().Ld(1).Store(State).Arg(0).Arg(1)
            .Load(State).Switch("case", "zero", "one").Go(CilOperation.Branch, "zero")
            .Label("one").Arg(0);
        if (branch is not (CilOperation.BranchIfTrue or CilOperation.BranchIfFalse)) code.Arg(1);
        var body = code.Go(branch, "taken").Op(CilOperation.Add).Op(CilOperation.Return)
            .Label("taken").Op(CilOperation.Subtract).Op(CilOperation.Return)
            .Label("zero").Op(CilOperation.Pop).Op(CilOperation.Return).Zeroed();

        var threaded = StateMachines.AssertEquivalent(body, growth: 0);

        Assert.False(StateMachines.Uses(threaded, State));
        Assert.Contains(threaded.Instructions, instruction => instruction.Operation == branch);
        Assert.DoesNotContain(threaded.Instructions, static instruction => instruction.Operation is CilOperation.Duplicate or CilOperation.Pop);
    }

    // yield return a; yield return b; read by a loop: the loop's body runs in state 1 and in state 2.
    private static IntegerCode TwoYields() => new IntegerCode()
        .Go(CilOperation.Branch, "next")
        .Label("body").Load(Sum).Ld(3).Op(CilOperation.Add).Load(Index).Op(CilOperation.Add).Store(Sum)
        .Label("next").Load(State).Switch("case", "zero", "one", "two")
        .Go(CilOperation.Branch, "done")
        .Label("zero").Arg(0).Store(Index).Ld(1).Store(State).Go(CilOperation.Branch, "body")
        .Label("one").Arg(1).Store(Index).Ld(2).Store(State).Go(CilOperation.Branch, "body")
        .Label("two").Label("done").Load(Sum).Op(CilOperation.Return);

    [Fact]
    public void ABodyThatRunsInTwoStatesIsCopied()
    {
        var threaded = StateMachines.AssertEquivalent(TwoYields().Zeroed());

        Assert.False(StateMachines.Uses(threaded, State));
        Assert.Equal(2, threaded.Instructions.Count(static instruction => instruction is
        { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: Sum } }));
        // Two passes in a row: no loop is left.
        Assert.False(StateMachines.HasLoop(threaded));
    }

    [Fact]
    public void ACopyBeyondTheBudgetLeavesTheSwitch()
    {
        var code = new IntegerCode().Go(CilOperation.Branch, "next").Label("body");
        for (var index = 0; index < 20; index++) code.Load(Sum).Ld(index).Op(CilOperation.Add).Store(Sum);
        var body = code.Label("next").Load(State).Switch("case", "zero", "one", "two").Go(CilOperation.Branch, "two")
            .Label("zero").Ld(1).Store(State).Go(CilOperation.Branch, "body")
            .Label("one").Ld(2).Store(State).Go(CilOperation.Branch, "body")
            .Label("two").Load(Sum).Op(CilOperation.Return).Zeroed();

        Assert.Same(body, StateMachines.Threader(growth: 0).Rewrite(body));
        Assert.NotSame(body, StateMachines.AssertEquivalent(body, growth: 80));
    }

    // A method of any number of machines tries so many, and no more.
    [Fact]
    public void AMethodOfManyMachinesTriesTheFirst()
    {
        const int machines = 40;
        var code = new IntegerCode();
        for (var state = 0; state < machines; state++)
        {
            code.Ld(state % 2).Store(state).Load(state).Go(CilOperation.BranchIfFalse, $"off{state}").Arg(0).Op(CilOperation.Pop).Label($"off{state}");
        }
        var threaded = StateMachines.Threader().Rewrite(code.Ld(0).Op(CilOperation.Return).Zeroed(machines));

        Assert.Equal(Enumerable.Range(32, machines - 32), Enumerable.Range(0, machines).Where(state => StateMachines.Uses(threaded, state)));
    }

    // do { state = 0; for (...) if (...) state = 1; } while (state != 0), as a bubble sort: the inner loop sets what only
    // the outer one tests.
    [Fact]
    public void ALoopThatLeavesTheTestToTheOneAroundItStaysWhole()
    {
        var body = new IntegerCode().Ld(4).Store(Sum)
            .Label("pass").Ld(0).Store(State).Ld(0).Store(Index).Go(CilOperation.Branch, "more")
            .Label("each").Load(Index).Load(Sum).Go(CilOperation.BranchIfNotEqual, "kept").Ld(1).Store(State)
            .Label("kept").Load(Index).Ld(1).Op(CilOperation.Add).Store(Index)
            .Label("more").Load(Index).Ld(5).Go(CilOperation.BranchIfNotEqual, "each")
            .Load(Sum).Ld(1).Op(CilOperation.Subtract).Store(Sum)
            .Load(State).Go(CilOperation.BranchIfTrue, "pass")
            .Load(Sum).Op(CilOperation.Return).Zeroed();

        Assert.Same(body, StateMachines.AssertEquivalent(body));
    }

    // Take's machine: 1 and 2 are its start and its first step, and it counts on from 3 in the loop. Of the three tests only
    // the loop's are left, on what it counted.
    [Fact]
    public void AMachineThatCountsLeavesItsStartOutOfTheLoop()
    {
        var body = new IntegerCode().Ld(1).Store(State)
            .Label("next").Load(State).Ld(1).Go(CilOperation.BranchIfEqual, "start").Load(State).Ld(2).Go(CilOperation.BranchIfEqual, "first")
            .Go(CilOperation.Branch, "count")
            .Label("start").Ld(100).Store(Sum).Ld(2).Store(State).Go(CilOperation.Branch, "next")
            .Label("first").Load(Sum).Ld(10).Op(CilOperation.Add).Store(Sum).Ld(3).Store(State)
            .Label("count").Load(State).Ld(3).Op(CilOperation.Subtract).Arg(0).Go(CilOperation.BranchIfGreaterThanOrEqualSigned, "done")
            .Load(State).Ld(1).Op(CilOperation.Add).Store(State).Load(Sum).Ld(1).Op(CilOperation.Add).Store(Sum).Go(CilOperation.Branch, "next")
            .Label("done").Load(Sum).Op(CilOperation.Return).Zeroed();

        var threaded = StateMachines.AssertEquivalent(body, counting: new CountingStoreFinder());

        Assert.NotSame(body, threaded);
        Assert.Equal(2, threaded.Instructions.Count(static instruction => instruction.Operation == CilOperation.BranchIfEqual));
        Assert.Equal(2, threaded.Instructions.Count(static instruction => instruction.Operation == CilOperation.BranchIfGreaterThanOrEqualSigned));
        Assert.Same(body, StateMachines.Threader().Rewrite(body));
    }

    // The copies' own instructions fit some budgets that the branches between them do not.
    [Fact]
    public void WhatIsWrittenFitsTheBudgetWithItsBranches()
    {
        var body = TwoYields().Zeroed();
        var written = StateMachines.Threader(growth: 80).Rewrite(body).Instructions.Length - body.Instructions.Length;

        for (var growth = written - 8; growth < written; growth++) Assert.Same(body, StateMachines.Threader(growth).Rewrite(body));
        Assert.NotSame(body, StateMachines.Threader(written).Rewrite(body));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void ItNeedsEachOfItsActors(int missing)
    {
        T Actor<T>(int position, T actor) where T : class => position == missing ? null! : actor;
        var dominance = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder());

        Assert.Throws<ArgumentNullException>(() => new LocalStateThreader(
            Actor<IStateLocalFinder>(0, new StateLocalFinder(new SlotAccessReader(), new NoHandledLocals(), new CountingStoreFinder(), new CopySourceReader(new SlotAccessReader()))),
            Actor<IThreadableCodeReader>(1, new ThreadableCodeReader(new SwitchCaseReader(), new CountingStoreFinder())),
            Actor<IStateThreadedMethodReader>(2, new StateThreadedMethodReader(new NoHandledLocals())),
            Actor(3, new ControlFlowGraphBuilderFactory().Create()),
            Actor<IStatePathFinder>(4, new StatePathFinder(new StateEntryFinder(), new StateLivenessReader(), new LostStateFinder(new HandlerCodeReader()), new StateBlockEvaluator([], new StateNumberEraser()), int.MaxValue)),
            Actor<IRegionPathVerifier>(5, new RegionPathVerifier(new RegionBoundBlockFinder(), new StateDestinationResolver(), new StateLayoutPlanner(new CopyPlaceFinder()))),
            Actor<IUntestedLoopVerifier>(6, new UntestedLoopVerifier(new ControlFlowNaturalLoopAnalyzer(dominance))),
            Actor<IStatePathWriter>(7, new StatePathWriter(new StateDestinationResolver(), new StateLayoutPlanner(new CopyPlaceFinder()))),
            Actor<ISingleEntryLoopProver>(8, new SingleEntryLoopProver(dominance)), 64));
    }

    // Two machines, each with a body to copy: with the budget for one copy, the second keeps its tests.
    [Fact]
    public void TheMachinesOfAMethodShareItsBudget()
    {
        const int first = 0, second = 3;
        IntegerCode Machine(IntegerCode code, string name, int state)
        {
            code.Go(CilOperation.Branch, name + "next").Label(name + "body");
            for (var index = 0; index < 20; index++) code.Load(Sum).Ld(index).Op(CilOperation.Add).Store(Sum);
            return code.Label(name + "next")
                .Load(state).Ld(0).Go(CilOperation.BranchIfEqual, name + "zero").Load(state).Ld(1).Go(CilOperation.BranchIfEqual, name + "one")
                .Go(CilOperation.Branch, name + "done")
                .Label(name + "zero").Ld(1).Store(state).Go(CilOperation.Branch, name + "body")
                .Label(name + "one").Ld(2).Store(state).Go(CilOperation.Branch, name + "body")
                .Label(name + "done");
        }
        var body = Machine(Machine(new(), "a", first), "b", second).Load(Sum).Op(CilOperation.Return).Zeroed(locals: 4);

        var one = StateMachines.AssertEquivalent(body, growth: 80);
        var both = StateMachines.AssertEquivalent(body, growth: 160);

        Assert.Equal((false, true), (StateMachines.Uses(one, first), StateMachines.Uses(one, second)));
        Assert.Equal((false, false), (StateMachines.Uses(both, first), StateMachines.Uses(both, second)));
        Assert.InRange(one.Instructions.Length, body.Instructions.Length + 1, body.Instructions.Length + 80);
    }

    // Two states that each go to the other or on to themselves, either of them first: without the switch, their loop is
    // entered at both.
    [Fact]
    public void ALoopThatWouldBeEnteredTwiceKeepsItsSwitch()
    {
        var body = new IntegerCode()
            .Ld(0).Store(State).Arg(0).Go(CilOperation.BranchIfFalse, "next").Ld(1).Store(State)
            .Label("next").Load(Index).Ld(1).Op(CilOperation.Add).Store(Index)
            .Load(Index).Arg(1).Go(CilOperation.BranchIfGreaterThanSigned, "done")
            .Load(State).Switch("case", "zero", "one").Go(CilOperation.Branch, "done")
            .Label("zero").Load(Sum).Ld(3).Op(CilOperation.Add).Store(Sum).Ld(1).Store(State).Go(CilOperation.Branch, "next")
            .Label("one").Load(Sum).Ld(5).Op(CilOperation.Add).Store(Sum).Ld(0).Store(State).Go(CilOperation.Branch, "next")
            .Label("done").Load(Sum).Op(CilOperation.Return).Zeroed();

        Assert.Same(body, StateMachines.AssertEquivalent(body, growth: 1000));
    }

    // Proofs name instructions by offset.
    [Fact]
    public void ABodyWithProofsStays()
    {
        var body = ListIterator().Zeroed();
        var bounds = body with { ArrayBoundsProof = new(body.Instructions, body.Locals, body.LocalSignatureTypes, []) };
        var checks = body with { IntegerCheckProof = new(body.Instructions, [], []) };

        Assert.Same(bounds, StateMachines.Threader().Rewrite(bounds));
        Assert.Same(checks, StateMachines.Threader().Rewrite(checks));
        Assert.Throws<ArgumentNullException>(() => StateMachines.Threader().Rewrite(null!));
    }

    // Machines of random states, whose code sets the next state on one path or two, tests copies of it, and runs until its
    // fuel is out.
    [Fact]
    public void RandomMachinesReturnWhatTheyDid()
    {
        var random = new Random(20261224);
        var changed = 0;
        for (var machine = 0; machine < 3000; machine++)
        {
            var body = Machine(random);
            if (!ReferenceEquals(StateMachines.AssertEquivalent(body, random.Next(4) * 100), body)) changed++;
        }
        Assert.InRange(changed, 500, 2999);
    }

    private static CilMethodBody Machine(Random random)
    {
        const int fuel = 1, copy = 3;
        var states = random.Next(2, 6);
        var code = new IntegerCode().Ld(random.Next(8, 30)).Arg(1).Op(CilOperation.Add).Store(fuel);
        if (random.Next(2) == 0) code.Ld(random.Next(states)).Store(State);
        code.Label("next").Load(fuel).Ld(1).Op(CilOperation.Subtract).Store(fuel)
            .Load(fuel).Ld(0).Go(CilOperation.BranchIfLessThanSigned, "done");
        var labels = Enumerable.Range(0, states).Select(static state => $"state{state}").ToArray();
        if (random.Next(2) == 0) code.Load(State).Store(copy).Load(copy);
        else code.Load(State);
        switch (random.Next(3))
        {
            case 0:
                code.Switch("case", labels);
                break;
            case 1:
                code.Ld(1).Op(CilOperation.Add).Ld(1).Op(CilOperation.Subtract).Switch("case", labels);
                break;
            default:
                code.Op(CilOperation.Pop);
                for (var state = 0; state < states; state++) code.Load(State).Ld(state).Go(CilOperation.BranchIfEqual, labels[state]);
                break;
        }
        code.Go(CilOperation.Branch, "done");
        for (var state = 0; state < states; state++)
        {
            code.Label(labels[state]).Load(Sum).Ld(random.Next(1, 100)).Op(CilOperation.Add).Store(Sum);
            if (random.Next(2) == 0)
            {
                code.Load(fuel).Arg(0).Go(CilOperation.BranchIfGreaterThanSigned, $"other{state}")
                    .Ld(random.Next(states + 1)).Store(State).Go(CilOperation.Branch, state + 1 < states && random.Next(3) == 0 ? labels[random.Next(state + 1, states)] : "next")
                    .Label($"other{state}");
            }
            if (random.Next(5) != 0) code.Ld(random.Next(states + 1)).Store(State);
            code.Go(CilOperation.Branch, "next");
        }
        return code.Label("done").Load(Sum).Load(State).Op(CilOperation.Add).Op(CilOperation.Return).Zeroed(locals: 4);
    }
}
