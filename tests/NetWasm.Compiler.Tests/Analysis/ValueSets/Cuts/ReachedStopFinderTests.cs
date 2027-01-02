// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Analysis.ValueSets.Cuts;
using NetWasm.Compiler.Analysis.ValueSets.Reach;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.Cuts;

public sealed class ReachedStopFinderTests
{
    // Blocks 0 (tests the argument), 1 (the stop) and 2 (the end).
    private static readonly ManagedMethodBody Stops = Body(Take, [], At(CilOperation.LoadArgument, 0), To(CilOperation.BranchIfFalse, 4),
        Op(CilOperation.LoadNull), new(0, 1, CilOperation.Throw, new CilOperand.NeverRuns { RuledOut = true }),
        Number(0), Op(CilOperation.Return));

    [Fact]
    public void AStopNoValueLeadsToIsNotFound() => Assert.Equal((null, 1), Find(Stops, [true, false, true]));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AStopAValueLeadsToIsFound(bool constructed) =>
        Assert.Equal((new ReachedStop(Take, Stops.Body.Instructions[3]), 2), Find(Stops, [true, true, true], constructed));

    // The throw after a call that never returns is no stop of this kind, so nothing is followed again.
    [Fact]
    public void AProgramWithoutAStopIsNotFollowedAgain() => Assert.Equal((null, 0), Find(Body(Take, [],
        Op(CilOperation.LoadNull), new(0, 1, CilOperation.Throw, new CilOperand.NeverRuns())), [true]));

    [Fact]
    public void TheProgramAndItsRootsAreRequired()
    {
        var finder = new ReachedStopFinder(new Runner(Stops, []), new Runner(Stops, []));
        Assert.Throws<ArgumentNullException>("program", () => finder.Find(null!, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>("roots", () => finder.Find(ValidationTestData.Program(), null!));
    }

    [Fact]
    public void TheRunnersAreRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new ReachedStopFinder(null!, new Runner(Stops, [])));
        Assert.Throws<ArgumentNullException>(() => new ReachedStopFinder(new Runner(Stops, []), null!));
    }

    // What the first look cannot tell apart, the closer one does.
    [Fact]
    public void AStopOnlyTheFirstLookReachesIsNotFound() => Assert.Equal((null, 2), Find(Stops, [true, true, true], closerRuns: [true, false, true]));

    // The stop after a call the cut took never to end. The search finds by itself whether it does.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AStopAfterACallThatEndsIsFound(bool ends)
    {
        var callee = Method(70, "Callee", Program, true, NoResult);
        CilInstruction[] calls = [With(CilOperation.Call, callee), Op(CilOperation.LoadNull), new(0, 1, CilOperation.Throw, new CilOperand.NeverRuns { RuledOut = true })];
        CilInstruction[] called = ends ? [Op(CilOperation.Return)] : [Op(CilOperation.LoadNull), Op(CilOperation.Throw)];
        var program = ValidationTestData.Program() with
        {
            EntryPoint = Main.Definition,
            Methods = new[] { Body(Main, [], calls), Body(callee, [], called) }
                .ToImmutableDictionary(static body => body.Method.Definition.Key).ToProgramDictionary(),
        };
        var found = new ReachedStopFinder(ProgramValueFlows.Runner(), ProgramValueFlows.Runner()).Find(program, ReachabilityRoots.Empty);
        Assert.Equal(ends ? (Main.CanonicalName, 2) : (null, null), (found?.Method.CanonicalName, found?.Stop.Offset));
    }

    private static (ReachedStop? Found, int Runs) Find(ManagedMethodBody body, bool[] runs, bool constructed = false, bool[]? closerRuns = null)
    {
        var runner = new Runner(body, runs);
        var closer = new Runner(body, closerRuns ?? runs);
        var program = ValidationTestData.Program();
        var found = new ReachedStopFinder(runner, closer).Find(constructed
            ? program with { ConstructedMethods = new[] { body }.ToImmutableDictionary(static method => method.Method.CanonicalName).ToProgramDictionary() }
            : program with { Methods = new[] { body }.ToImmutableDictionary(static method => method.Method.Definition.Key).ToProgramDictionary() },
            ReachabilityRoots.Empty);
        return (found, runner.Runs + closer.Runs);
    }

    private sealed class Runner(ManagedMethodBody body, bool[] runs) : IValueFlowRunner
    {
        public int Runs { get; private set; }

        public ValueFlowRuns Run(ReachableProgram program, ReachabilityRoots roots, ImmutableArray<ValueFlowScope> scopes)
        {
            Runs++;
            return new([body], [new(new ValueFlowGraph(), [new(body, new([]), runs)])]);
        }
    }
}
