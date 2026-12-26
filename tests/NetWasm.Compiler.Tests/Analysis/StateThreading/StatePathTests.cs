// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.StateThreading;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading;

// The paths a method's state settles, where its protected regions let them go, and the body written from them.
public sealed class StatePathTests
{
    private static StateThreadedMethod Method(CilMethodBody body, params int[] locals) =>
        new(StateMachines.Graph(body), [.. locals], new SwitchCaseReader().Read(body.Instructions));

    // A path that decides nothing.
    private static StatePath Runs(ImmutableArray<CilInstruction> instructions, StatePoint? taken, StatePoint? next) =>
        new(instructions, taken, next, Decided: false);

    private static CilExceptionRegion Region(CilExceptionRegionKind kind, IntegerCode code, string start, string handler, string end, string? filter = null) =>
        new(kind, code[start], code[filter ?? handler] - code[start], code[handler], code[end] - code[handler],
            kind == CilExceptionRegionKind.Catch ? new EntityKey(new AssemblyIdentity("fixture"), 0x02000003) : null, filter is null ? null : code[filter]);

    // Each entry knows nothing of the state but a start whose locals are zeroed; a catch and a filter get an exception.
    [Fact]
    public void AMethodIsEnteredAtItsStartAndItsHandlers()
    {
        var body = new IntegerCode()
            .Load(0).Op(CilOperation.Pop)
            .Label("try").Go(CilOperation.Leave, "second")
            .Label("filter").Op(CilOperation.Pop).Ld(1).Op(CilOperation.EndFilter)
            .Label("handler").Op(CilOperation.Pop).Go(CilOperation.Leave, "end")
            .Label("second").Op(CilOperation.Nop).Label("try2").Go(CilOperation.Leave, "third")
            .Label("catch").Op(CilOperation.Pop).Go(CilOperation.Leave, "end")
            .Label("third").Op(CilOperation.Nop).Label("try3").Go(CilOperation.Leave, "end")
            .Label("finally").Op(CilOperation.EndFinally)
            .Label("end").Ld(0).Op(CilOperation.Return)
            .Body([CliValueKind.I4], code =>
            [
                Region(CilExceptionRegionKind.Filter, code, "try", "handler", "second", "filter"),
                Region(CilExceptionRegionKind.Catch, code, "try2", "catch", "third"),
                Region(CilExceptionRegionKind.Finally, code, "try3", "finally", "end"),
            ]);
        var blocks = new Blocks();

        var paths = new StatePathFinder(new StateEntryFinder(), new StateLivenessReader(), blocks).Find(Method(body with { InitializesLocals = true }, 0), 100)!;
        var unset = new StatePathFinder(new StateEntryFinder(), new StateLivenessReader(), blocks).Find(Method(body, 0), 100)!;

        Assert.Equal(["0", "", "", "", ""], paths.Entries.Select(static entry => string.Join(",", entry.Values)));
        Assert.Equal([0, 1, 1, 0, 1], paths.Entries.Select(static entry => entry.Stack.Length));
        Assert.Null(Assert.Single(unset.Entries[0].Values));
    }

    // An earlier rewrite took the value the finally tests and left the test, as it may in code nothing reaches.
    [Fact]
    public void AHandlerOfCodeNothingReachesIsNotEnteredAndGoes()
    {
        var graph = StateMachines.Graph(new IntegerCode()
            .Label("start").Go(CilOperation.Branch, "end")
            .Label("try").Go(CilOperation.Leave, "end")
            .Label("finally").Go(CilOperation.BranchIfFalse, "leave").Label("leave").Op(CilOperation.EndFinally)
            .Label("filtered").Go(CilOperation.Leave, "end")
            .Label("filter").Op(CilOperation.EndFilter).Label("handler").Go(CilOperation.Leave, "end")
            .Label("end").Ld(0).Op(CilOperation.Return)
            .Body([CliValueKind.I4], code =>
            [
                Region(CilExceptionRegionKind.Finally, code, "try", "finally", "filtered"),
                Region(CilExceptionRegionKind.Filter, code, "filtered", "handler", "end", "filter"),
            ]));

        var entry = Assert.Single(new StateEntryFinder().Find(new(graph, [0], new SwitchCaseReader().Read(graph.MethodBody.Instructions))));
        Assert.Equal(0, entry.Offset);
        StatePoint start = new(0, [null], []), end = new(graph.Blocks[^1].Index, [null], []);
        StatePaths paths = new([start], new Dictionary<StatePoint, StatePath>
        {
            [start] = Runs([], null, end),
            [end] = Runs(graph.Blocks[^1].Instructions, null, null),
        }, [start, end]);
        Assert.True(new RegionPathVerifier(new RegionBoundBlockFinder()).Verify(graph, paths));
        var body = new StatePathWriter(new StateDestinationResolver(), new StateLayoutPlanner()).Write(graph, paths);
        Assert.Equal("LoadInt32 Return", Show(body));
        Assert.Empty(body.ExceptionRegions);
    }

    // Next is followed first, a point once, and a state nothing reads is no part of a point.
    [Fact]
    public void EachPointIsRunOnce()
    {
        var body = new IntegerCode()
            .Ld(0).Go(CilOperation.BranchIfTrue, "b").Label("a").Op(CilOperation.Nop).Label("b").Load(0).Op(CilOperation.Return).Zeroed(locals: 2);
        var blocks = new Blocks((0, new(3, 2, [5, 7])), (1, new(null, 3, [5, 8])));

        var paths = new StatePathFinder(new StateEntryFinder(), new StateLivenessReader(), blocks).Find(Method(body, 0, 1), 100)!;

        Assert.Equal([0, 1, 2], paths.Order.Select(static point => point.Block));
        Assert.Equal([5, null], paths.Order[2].Values);
        Assert.Equal(paths.Order[2], paths.Paths[paths.Order[0]].Taken);
    }

    [Fact]
    public void AMethodThatCannotBeFollowedOrIsTooLongHasNoPaths()
    {
        var body = new IntegerCode().Ld(1).Op(CilOperation.Return).Zeroed();
        StatePaths? Find(Blocks blocks, int limit) => new StatePathFinder(new StateEntryFinder(), new StateLivenessReader(), blocks).Find(Method(body, 0), limit);

        Assert.NotNull(Find(new Blocks { Length = 2 }, 2));
        Assert.Null(Find(new Blocks { Length = 2 }, 1));
        Assert.Null(Find(new Blocks { Refuses = true }, 100));
        Assert.Null(Find(new Blocks { Decides = false }, 100));
        Assert.Throws<ArgumentNullException>(() => Find(null!, 1));
        Assert.Throws<ArgumentNullException>(() => new StatePathFinder(null!, new StateLivenessReader(), new Blocks()));
        Assert.Throws<ArgumentNullException>(() => new StatePathFinder(new StateEntryFinder(), null!, new Blocks()));
        Assert.Throws<ArgumentNullException>(() => new StateEntryFinder().Find(null!));
        Assert.Throws<ArgumentNullException>(() => new StatePathFinder(new StateEntryFinder(), new StateLivenessReader(), new Blocks()).Find(null!, 1));
    }

    private static StatePaths Reached(params StatePoint[] points) =>
        new([points[0]], points.ToDictionary(static point => point, static _ => Runs([], null, null)), [.. points]);

    // nop (falls into) try { nop; leave } catch { pop; leave } then a jump over a second try, which nothing falls into.
    private static ControlFlowGraph Protected() => StateMachines.Graph(new IntegerCode()
        .Go(CilOperation.BranchIfTrue, "far").Label("before").Op(CilOperation.Nop)
        .Label("try").Op(CilOperation.Nop).Go(CilOperation.Leave, "far")
        .Label("catch").Op(CilOperation.Pop).Go(CilOperation.Leave, "far")
        .Label("far").Ld(0).Op(CilOperation.Return)
        .Body([CliValueKind.I4], code => [Region(CilExceptionRegionKind.Catch, code, "try", "catch", "far")]));

    [Fact]
    public void ABlockInARegionOrBeforeOneIsEnteredInOneState()
    {
        var graph = Protected();
        var regions = new RegionPathVerifier(new RegionBoundBlockFinder());
        StatePoint At(int block, int? state = null) => new(block, [state], []);

        // Blocks: 0 the test, 1 before the try, 2 the try, 3 the catch, 4 after it.
        Assert.True(regions.Verify(graph, Reached(At(0), At(1), At(2), At(3), At(4), At(4, 1), At(0, 1))));
        Assert.False(regions.Verify(graph, Reached(At(0), At(1), At(1, 1), At(2), At(3))));
        Assert.False(regions.Verify(graph, Reached(At(0), At(1), At(2), At(2, 1), At(3))));
        Assert.False(regions.Verify(graph, Reached(At(0), At(1), At(2), At(3), At(3, 1))));
        Assert.False(regions.Verify(graph, Reached(At(0), At(3), At(4))));
        Assert.True(regions.Verify(StateMachines.Graph(new IntegerCode().Ld(0).Op(CilOperation.Return).Zeroed()), Reached(At(0), At(0, 1))));
        Assert.Throws<ArgumentNullException>(() => regions.Verify(null!, Reached(At(0))));
        Assert.Throws<ArgumentNullException>(() => regions.Verify(graph, null!));
        Assert.Throws<ArgumentNullException>(() => new RegionPathVerifier(null!));
        Assert.Throws<ArgumentNullException>(() => new RegionBoundBlockFinder().Find(null!));
    }

    // Blocks: 0 the entry, 1 the loop's start, 2 its end, 3 after it.
    [Fact]
    public void ALoopThatDoesNotTestTheStateIsCopiedWholeOrNotAtAll()
    {
        var graph = StateMachines.Graph(new IntegerCode()
            .Arg(0).Go(CilOperation.BranchIfFalse, "loop").Label("loop").Arg(0).Go(CilOperation.BranchIfFalse, "end")
            .Go(CilOperation.Branch, "loop").Label("end").Ld(0).Op(CilOperation.Return).Zeroed());
        var loops = new UntestedLoopVerifier(new ControlFlowNaturalLoopAnalyzer(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder())));
        StatePoint At(int block, int? state = null) => new(block, [state], []);
        StatePaths Paths(bool decided, params (StatePoint From, StatePoint? Taken, StatePoint? Next)[] paths) => new([paths[0].From],
            paths.ToDictionary(static path => path.From, path => new StatePath([], path.Taken, path.Next, decided)),
            [.. paths.Select(static path => path.From)]);
        (StatePoint, StatePoint?, StatePoint?)[] once =
            [(At(0), At(1), null), (At(1), At(3), At(2)), (At(2), At(1), null), (At(3), null, null), (At(3, 1), null, null)];
        (StatePoint, StatePoint?, StatePoint?)[] whole = [(At(0), At(1, 0), At(1, 1)), (At(1, 0), At(3), At(2, 0)),
            (At(2, 0), At(1, 0), null), (At(1, 1), At(3), At(2, 1)), (At(2, 1), At(1, 1), null), (At(3), null, null)];
        (StatePoint, StatePoint?, StatePoint?)[] split = [(At(0), At(1, 0), null), (At(1, 0), At(3), At(2, 0)),
            (At(2, 0), At(1, 1), null), (At(1, 1), At(3), At(2, 1)), (At(2, 1), At(1, 1), null), (At(3), null, null)];

        Assert.True(loops.Verify(graph, Paths(false, once)));
        Assert.True(loops.Verify(graph, Paths(false, whole)));
        Assert.False(loops.Verify(graph, Paths(false, split)));
        Assert.True(loops.Verify(graph, Paths(true, split)));
        Assert.Throws<ArgumentNullException>(() => loops.Verify(null!, Paths(false, split)));
        Assert.Throws<ArgumentNullException>(() => loops.Verify(graph, null!));
        Assert.Throws<ArgumentNullException>(() => new UntestedLoopVerifier(null!));
    }

    // The catch leaves the machine: one that went back to it would bring a state no path knows.
    [Fact]
    public void AMachineWhoseTryRunsInTwoStatesStays()
    {
        const int state = 0, sum = 1;
        IntegerCode Machine(CilOperation go) => new IntegerCode()
            .Go(CilOperation.Branch, "next")
            .Label("body").Load(sum).Ld(1).Op(CilOperation.Add).Store(sum)
            .Label("try").Load(sum).Ld(3).Op(CilOperation.Add).Store(sum).Go(go, "next")
            .Label("catch").Op(CilOperation.Pop).Go(go, "done")
            .Label("next").Load(state).Switch("case", "zero", "one").Go(CilOperation.Branch, "done")
            .Label("zero").Ld(1).Store(state).Go(CilOperation.Branch, "body")
            .Label("one").Ld(2).Store(state).Go(CilOperation.Branch, "body")
            .Label("done").Load(sum).Op(CilOperation.Return);
        var plain = Machine(CilOperation.Branch).Zeroed();
        var guarded = Machine(CilOperation.Leave).Body([CliValueKind.I4, CliValueKind.I4],
            code => [Region(CilExceptionRegionKind.Catch, code, "try", "catch", "next")]) with
        { InitializesLocals = true };

        Assert.NotSame(plain, StateMachines.Threader().Rewrite(plain));
        Assert.Same(guarded, StateMachines.Threader().Rewrite(guarded));
    }

    // A filter is part of its handler's row.
    [Fact]
    public void AFilterIsEnteredInOneState()
    {
        var graph = StateMachines.Graph(new IntegerCode()
            .Label("try").Go(CilOperation.Leave, "end")
            .Label("filter").Op(CilOperation.Pop).Ld(1).Op(CilOperation.EndFilter)
            .Label("handler").Op(CilOperation.Pop).Go(CilOperation.Leave, "end")
            .Label("end").Ld(0).Op(CilOperation.Return)
            .Body([CliValueKind.I4], code => [Region(CilExceptionRegionKind.Filter, code, "try", "handler", "end", "filter")]));
        StatePoint At(int block, int? state = null) => new(block, [state], []);

        Assert.True(new RegionPathVerifier(new RegionBoundBlockFinder()).Verify(graph, Reached(At(0), At(1), At(2), At(3), At(3, 1))));
        Assert.False(new RegionPathVerifier(new RegionBoundBlockFinder()).Verify(graph, Reached(At(0), At(1), At(1, 1), At(2), At(3))));
    }

    // A try at the method's start has nothing before it, and a jump before a try does not fall into it.
    [Fact]
    public void ABlockThatDoesNotFallIntoARegionMayBeCopied()
    {
        var graph = StateMachines.Graph(new IntegerCode()
            .Label("try").Go(CilOperation.Leave, "jump").Label("catch").Op(CilOperation.Pop).Go(CilOperation.Leave, "jump")
            .Label("jump").Go(CilOperation.Branch, "end")
            .Label("try2").Go(CilOperation.Leave, "end").Label("catch2").Op(CilOperation.Pop).Go(CilOperation.Leave, "end")
            .Label("end").Ld(0).Op(CilOperation.Return)
            .Body([CliValueKind.I4], code =>
            [
                Region(CilExceptionRegionKind.Catch, code, "try", "catch", "jump"),
                Region(CilExceptionRegionKind.Catch, code, "try2", "catch2", "end"),
            ]));
        StatePoint At(int block, int? state = null) => new(block, [state], []);

        Assert.True(new RegionPathVerifier(new RegionBoundBlockFinder()).Verify(graph, Reached(At(0), At(1), At(2), At(2, 1), At(3), At(4), At(5))));
    }

    [Fact]
    public void OnlyALoopEnteredAtOneBlockIsProved()
    {
        var loops = new SingleEntryLoopProver(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()));
        var nested = new IntegerCode()
            .Label("outer").Op(CilOperation.Nop).Label("inner").Arg(0).Go(CilOperation.BranchIfTrue, "inner")
            .Arg(1).Go(CilOperation.BranchIfTrue, "outer").Ld(0).Op(CilOperation.Return).Zeroed();
        var twice = new IntegerCode()
            .Arg(0).Go(CilOperation.BranchIfTrue, "b").Label("a").Op(CilOperation.Nop)
            .Label("b").Arg(1).Go(CilOperation.BranchIfTrue, "a").Ld(0).Op(CilOperation.Return).Zeroed();

        Assert.True(loops.Prove(StateMachines.Graph(nested)));
        Assert.False(loops.Prove(StateMachines.Graph(twice)));
        Assert.Throws<ArgumentNullException>(() => loops.Prove(null!));
        Assert.Throws<ArgumentNullException>(() => new SingleEntryLoopProver(null!));
    }

    private static readonly CilInstruction Nop = new(0, 1, CilOperation.Nop, new CilOperand.None());

    private static string Show(CilMethodBody body) => string.Join(" ", body.Instructions.Select(static instruction =>
        instruction.Operand is CilOperand.BranchTarget target ? $"{instruction.Operation}:{target.Offset}" : $"{instruction.Operation}"));

    // Points the state left no instruction are passed over, also from the entry, and those that only lead to each other
    // stay an endless loop at one of them.
    [Fact]
    public void AnEmptyPointIsPassedOver()
    {
        var graph = StateMachines.Graph(new IntegerCode()
            .Label("a").Go(CilOperation.Branch, "b").Label("b").Go(CilOperation.Branch, "c").Label("c").Go(CilOperation.Branch, "a").Zeroed());
        StatePoint a = new(0, [], []), b = new(1, [], []), c = new(2, [], []), copy = new(1, [1], []);
        CilMethodBody Write(params (StatePoint Point, StatePath Path)[] paths) => new StatePathWriter(new StateDestinationResolver(), new StateLayoutPlanner()).Write(graph,
            new([paths[0].Point], paths.ToDictionary(static path => path.Point, static path => path.Path), [.. paths.Select(static path => path.Point)]));

        // a and b are empty, so a copy of b takes its place; c goes on to the copy, which goes back to c.
        Assert.Equal("Branch:2 Nop Nop Branch:1", Show(Write((a, Runs([], null, b)), (b, Runs([], null, c)), (c, Runs([Nop], null, copy)), (copy, Runs([Nop], null, c)))));
        Assert.Equal("Branch:0", Show(Write((a, Runs([], null, b)), (b, Runs([], null, c)), (c, Runs([], null, b)))));
        // The entry's block is empty and goes on to the last one: the code starts with a branch there.
        Assert.Equal("Branch:3 Nop Branch:1 Nop Branch:1",
            Show(Write((a, Runs([], null, c)), (c, Runs([Nop], null, b)), (b, Runs([Nop], null, b)))));
    }

    [Fact]
    public void ARegionsBlocksStayWhereTheyAre()
    {
        var graph = Protected();
        StatePoint At(int block, int? state = null) => new(block, [state], []);
        var leave = Nop with { Operation = CilOperation.Leave };
        var exit = Nop with { Operation = CilOperation.Return };
        var paths = new Dictionary<StatePoint, StatePath>
        {
            [At(0)] = Runs([], null, At(1)),
            [At(1)] = Runs([], null, At(2)),
            [At(2)] = Runs([leave], At(4), null),
            [At(3)] = Runs([leave], At(4, 1), null),
            [At(4)] = Runs([exit], null, null),
            [At(4, 1)] = Runs([exit], null, null),
        };

        var body = new StatePathWriter(new StateDestinationResolver(), new StateLayoutPlanner()).Write(graph, new([At(0), At(3)], paths, [At(0), At(1), At(2), At(4), At(3), At(4, 1)]));

        // The block before the try holds a nop, which the way into the try falls from.
        Assert.Equal("Nop Leave:3 Leave:4 Return Return", Show(body));
        var region = Assert.Single(body.ExceptionRegions);
        Assert.Equal((1, 1, 2, 1), (region.TryOffset, region.TryLength, region.HandlerOffset, region.HandlerLength));
        Assert.Throws<ArgumentNullException>(() => new StatePathWriter(new StateDestinationResolver(), new StateLayoutPlanner()).Write(null!, null!));
        Assert.Throws<ArgumentNullException>(() => new StatePathWriter(new StateDestinationResolver(), new StateLayoutPlanner()).Write(graph, null!));
    }

    [Fact]
    public void TheWritersActorsNeedEverything()
    {
        var graph = Protected();
        var paths = Reached(new StatePoint(0, [null], []));
        var destinations = new Dictionary<StatePoint, StatePoint>();

        Assert.Throws<ArgumentNullException>(() => new StatePathWriter(null!, new StateLayoutPlanner()));
        Assert.Throws<ArgumentNullException>(() => new StatePathWriter(new StateDestinationResolver(), null!));
        Assert.Throws<ArgumentNullException>(() => new StateDestinationResolver().Resolve(null!, paths));
        Assert.Throws<ArgumentNullException>(() => new StateDestinationResolver().Resolve(graph, null!));
        Assert.Throws<ArgumentNullException>(() => new StateLayoutPlanner().Plan(null!, paths, destinations));
        Assert.Throws<ArgumentNullException>(() => new StateLayoutPlanner().Plan(graph, null!, destinations));
        Assert.Throws<ArgumentNullException>(() => new StateLayoutPlanner().Plan(graph, paths, null!));
    }

    [Fact]
    public void PointsAreEqualByWhatTheyHold()
    {
        var point = new StatePoint(1, [2, null], [3]);

        Assert.Equal(point, new(1, [2, null], [3]));
        Assert.Equal(point.GetHashCode(), new StatePoint(1, [2, null], [3]).GetHashCode());
        Assert.All(new StatePoint?[] { null, new(2, [2, null], [3]), new(1, [2, 0], [3]), new(1, [2, null], []) }, other => Assert.False(point.Equals(other)));
    }

    // Steps by block; any other block keeps `Length` instructions and goes nowhere.
    private sealed class Blocks(params (int Block, Step Step)[] steps) : IStateBlockEvaluator
    {
        public int Length { get; init; }
        public bool Refuses { get; init; }
        public bool Decides { get; init; } = true;

        public StateStep? Evaluate(StateThreadedMethod method, StatePoint point)
        {
            var step = steps.FirstOrDefault(step => step.Block == point.Block).Step;
            return Refuses ? null : new([.. Enumerable.Repeat(Nop, Length)], step?.Taken, step?.Next, step?.Values ?? point.Values, [], Decides);
        }
    }

    private sealed record Step(int? Taken, int? Next, ImmutableArray<int?> Values);
}
