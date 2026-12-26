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

public sealed class WithheldCodeVerifierTests
{
    // Blocks 0 (tests the argument), 1 (the stop) and 2 (the end).
    private static readonly ManagedMethodBody Stops = Body(Take, [], At(CilOperation.LoadArgument, 0), To(CilOperation.BranchIfFalse, 4),
        Op(CilOperation.LoadNull), new(0, 1, CilOperation.Throw, new CilOperand.NeverRuns { RuledOut = true }),
        Number(0), Op(CilOperation.Return));

    [Fact]
    public void AStopNoValueLeadsToIsFine() => Assert.Equal(1, Verify(Stops, [true, false, true]));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AStopAValueLeadsToFailsTheCompile(bool constructed)
    {
        var failure = Assert.Throws<CompilerException>(() => Verify(Stops, [true, true, true], constructed));
        Assert.Equal(DiagnosticCode.CompilerInvariant, failure.Diagnostic.Code);
        // It names the method, asks for a report and tells how to build the program meanwhile.
        Assert.Contains($"{Take.CanonicalName} at 0003", failure.Message, StringComparison.Ordinal);
        Assert.Contains("please report it", failure.Message, StringComparison.Ordinal);
        Assert.Contains("NetWasmManagedUntakenBranchElimination to Disabled", failure.Message, StringComparison.Ordinal);
    }

    // The throw after a call that never returns is no stop of this kind, so nothing is followed again.
    [Fact]
    public void AProgramWithoutAStopIsNotFollowedAgain() => Assert.Equal(0, Verify(Body(Take, [],
        Op(CilOperation.LoadNull), new(0, 1, CilOperation.Throw, new CilOperand.NeverRuns())), [true]));

    [Fact]
    public void TheProgramIsRequired() =>
        Assert.Throws<ArgumentNullException>(() => new WithheldCodeVerifier(new Runner(Stops, []), new Runner(Stops, [])).Verify(null!, ReachabilityRoots.Empty));

    [Fact]
    public void TheRunnersAreRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new WithheldCodeVerifier(null!, new Runner(Stops, [])));
        Assert.Throws<ArgumentNullException>(() => new WithheldCodeVerifier(new Runner(Stops, []), null!));
    }

    // What the first look cannot tell apart, the closer one does.
    [Fact]
    public void AStopOnlyTheFirstLookReachesIsFine() => Assert.Equal(2, Verify(Stops, [true, true, true], closerRuns: [true, false, true]));

    // The stop after a call the cut took never to end. The check finds by itself whether it does.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AStopAfterACallThatEndsFailsTheCompile(bool ends)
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
        var verifier = new WithheldCodeVerifier(ProgramValueFlows.Runner(), ProgramValueFlows.Runner());
        if (!ends) verifier.Verify(program, ReachabilityRoots.Empty);
        else Assert.Contains($"{Main.CanonicalName} at 0002", Assert.Throws<CompilerException>(() => verifier.Verify(program, ReachabilityRoots.Empty)).Message,
            StringComparison.Ordinal);
    }

    private static int Verify(ManagedMethodBody body, bool[] runs, bool constructed = false, bool[]? closerRuns = null)
    {
        var runner = new Runner(body, runs);
        var closer = new Runner(body, closerRuns ?? runs);
        var program = ValidationTestData.Program();
        new WithheldCodeVerifier(runner, closer).Verify(constructed
            ? program with { ConstructedMethods = new[] { body }.ToImmutableDictionary(static method => method.Method.CanonicalName).ToProgramDictionary() }
            : program with { Methods = new[] { body }.ToImmutableDictionary(static method => method.Method.Definition.Key).ToProgramDictionary() },
            ReachabilityRoots.Empty);
        return runner.Runs + closer.Runs;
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
