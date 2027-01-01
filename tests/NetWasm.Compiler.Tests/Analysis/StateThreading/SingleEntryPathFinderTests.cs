// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.StateThreading;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading;

// A machine that looks for the first element of each source before it loops over the rest, as Union's iterator does. The loop over the
// last source is entered after that source's first element, and from the loop over the source before it.
public sealed class SingleEntryPathFinderTests
{
    private const int State = 0;
    private const int Index = 1;
    private const int Sum = 2;
    private const int Length = 3;

    private static readonly IControlFlowDominanceAnalyzer Dominance = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder());

    // The second source is as long as the second argument. What an element adds depends on its source, its place and the elements before it.
    private static CilMethodBody Union(int elementLength)
    {
        var code = new IntegerCode().Arg(0).Store(Length).Ld(0).Store(State).Go(CilOperation.Branch, "next")
            .Label("element");
        for (var part = 0; part < elementLength; part++)
        {
            code.Load(Sum).Load(Sum).Op(CilOperation.Add).Load(State).Op(CilOperation.Add).Load(Index).Op(CilOperation.Add).Store(Sum);
        }

        return code
            .Label("next").Load(State).Ld(0).Go(CilOperation.BranchIfNotEqual, "more")
            .Label("start").Ld(0).Store(Index).Load(State).Ld(1).Op(CilOperation.Add).Store(State)
            .Load(Index).Load(Length).Go(CilOperation.BranchIfLessThanSigned, "element")
            .Load(State).Ld(1).Go(CilOperation.BranchIfNotEqual, "done").Arg(1).Store(Length).Go(CilOperation.Branch, "start")
            .Label("more").Load(Index).Ld(1).Op(CilOperation.Add).Store(Index)
            .Load(Index).Load(Length).Go(CilOperation.BranchIfLessThanSigned, "element")
            .Load(State).Ld(1).Go(CilOperation.BranchIfNotEqual, "done").Arg(1).Store(Length).Ld(-1).Store(Index)
            .Load(State).Ld(1).Op(CilOperation.Add).Store(State).Go(CilOperation.Branch, "more")
            .Label("done").Load(Sum).Op(CilOperation.Return).Zeroed(locals: 4);
    }

    private static CilMethodBody Thread(CilMethodBody body, int growth = 400) => LocalStateThreaderFactory.CreateForCounts(
        new ControlFlowGraphBuilderFactory().Create(), Dominance, OperandCalledMethodResolver.Instance, growth, new NoHandledLocals(),
        new StateCountingStoreFinder(new CountingStoreFinder())).Rewrite(body);

    // An element's code may be longer than a copy: the step to the next element is copied then.
    [Theory]
    [InlineData(1)]
    [InlineData(12)]
    public void EachSourceHasALoopEnteredAtOneBlock(int elementLength)
    {
        var body = Union(elementLength);

        var threaded = Thread(body);

        Assert.False(StateMachines.Uses(threaded, State));
        Assert.True(new SingleEntryLoopProver(Dominance).Prove(StateMachines.Graph(threaded)));
        for (var first = 0; first < 4; first++)
        {
            for (var second = 0; second < 4; second++) Assert.Equal(IntegerCode.Run(body, first, second, 0), IntegerCode.Run(threaded, first, second, 0));
        }
    }

    [Theory]
    [InlineData(20, true)]
    [InlineData(5, false)]
    public void PathsWithCopiesAreTakenUpToTheLimit(int limit, bool copies)
    {
        var found = Paths();

        var paths = new SingleEntryPathFinder(new Found(found), new IrreducibleCycleSplitter()).Find(Method(), limit)!;

        Assert.Equal(copies ? [0, 2, 1, 2] : [0, 1, 2], paths.Order.Select(static point => point.Block));
        Assert.Equal(copies, !ReferenceEquals(found, paths));
        Assert.Equal(paths.Order.Length, paths.Paths.Count);
        Assert.Equal(paths.Order.Length, paths.Order.Distinct().Count());
    }

    // The method starts at one of the two blocks, and a handler goes on at the other: each has a way in of its own.
    [Fact]
    public void AWayInLeadsToItsCopy()
    {
        var found = Paths();
        found = found with { Entries = [.. found.Order.Skip(1)], Order = [.. found.Order.Skip(1)] };

        var paths = new SingleEntryPathFinder(new Found(found), new IrreducibleCycleSplitter()).Find(Method(), 20)!;

        Assert.Equal([1, 2], paths.Entries.Select(static entry => entry.Block));
        Assert.Equal(3, paths.Order.Length);
        Assert.Single(paths.Entries, entry => !found.Entries.Contains(entry));
        Assert.Equal(paths.Order.Length, paths.Paths.Count);
    }

    // Both ways of a test may lead to one block, which has a copy here, and the method may be entered at one block twice.
    [Fact]
    public void WaysToOneBlockStayWays()
    {
        var found = Paths();
        var (start, first, second) = (found.Order[0], found.Order[1], found.Order[2]);
        found = found with
        {
            Entries = [start, start, second, second],
            Paths = new Dictionary<StatePoint, StatePath>(found.Paths)
            {
                [start] = found.Paths[start] with { Next = first },
                [second] = found.Paths[second] with { Taken = first },
            },
        };

        var paths = new SingleEntryPathFinder(new Found(found), new IrreducibleCycleSplitter()).Find(Method(), 100)!;

        Assert.NotSame(found, paths);
        Assert.Equal([0, 0, 2, 2], paths.Entries.Select(static entry => entry.Block));
        Assert.Equal(paths.Entries[0], paths.Entries[1]);
        Assert.Equal(paths.Entries[2], paths.Entries[3]);
        Assert.Equal(1, paths.Paths[paths.Entries[0]].Taken!.Block);
        Assert.Equal(paths.Paths[paths.Entries[0]].Taken, paths.Paths[paths.Entries[0]].Next);
        foreach (var point in paths.Order.Where(static point => point.Block == 2))
        {
            Assert.Equal(1, paths.Paths[point].Taken!.Block);
            Assert.Equal(paths.Paths[point].Taken, paths.Paths[point].Next);
        }

        Assert.Equal(paths.Order.Length, paths.Paths.Count);
        Assert.All(paths.Paths.Values.SelectMany(static path => new[] { path.Taken, path.Next }).OfType<StatePoint>(), next => Assert.True(paths.Paths.ContainsKey(next)));
    }

    [Fact]
    public void PathsThatCannotBeSplitStay()
    {
        var found = Paths();

        Assert.Same(found, new SingleEntryPathFinder(new Found(found), new NoSplit()).Find(Method(), 100));
        Assert.Null(new SingleEntryPathFinder(new Found(null), new NoSplit()).Find(Method(), 100));
    }

    private static StateThreadedMethod Method() => new(StateMachines.Graph(Union(1)), [State], new SwitchCaseReader().Read(Union(1).Instructions));

    // A test that goes to either of two blocks, which go on to each other.
    private static StatePaths Paths()
    {
        static StatePoint At(int block) => new(block, [], []);
        static StatePath Runs(StatePoint? taken, StatePoint? next) =>
            new([.. Enumerable.Repeat(new CilInstruction(0, 1, CilOperation.Nop, new CilOperand.None()), 2)], taken, next, Decided: true);
        return new([At(0)], new Dictionary<StatePoint, StatePath>
        {
            [At(0)] = Runs(At(1), At(2)),
            [At(1)] = Runs(null, At(2)),
            [At(2)] = Runs(null, At(1)),
        }, [At(0), At(1), At(2)]);
    }

    private sealed class Found(StatePaths? paths) : IStatePathFinder
    {
        public StatePaths? Find(StateThreadedMethod method, int instructionLimit) => paths;
    }

    private sealed class NoSplit : IIrreducibleCycleSplitter
    {
        public IrreducibleCycleSplit? Split(IrreducibleCycleSplitRequest request) => null;
    }
}
