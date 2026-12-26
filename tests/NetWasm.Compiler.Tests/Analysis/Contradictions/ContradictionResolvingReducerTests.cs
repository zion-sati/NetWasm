// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Contradictions;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.Contradictions;

public sealed class ContradictionResolvingReducerTests
{
    private readonly PendingContradiction _pending = new();
    private readonly ProgramContradictionRecorder _recorder;

    public ContradictionResolvingReducerTests() => _recorder = new(_pending);

    [Fact]
    public void ARoundThatContradictsNothingKeepsItsChanges()
    {
        var round = new Changing("round");
        var cut = new Changing("cut");

        Assert.Equal(["round"], new ContradictionResolvingReducer(round, _pending, cut).Reduce(Program(), ReachabilityRoots.Empty).Keys);
        Assert.Empty(cut.Programs);
    }

    [Fact]
    public void WhatTheBuildFoundIsCutBeforeAnyReductionRuns()
    {
        var round = new Changing("round");
        var reducer = new ContradictionResolvingReducer(round, _pending, new Changing("cut"));
        _recorder.Record("a kept fold");

        Assert.Equal(["cut"], reducer.Reduce(Program(), ReachabilityRoots.Empty).Keys);
        Assert.Empty(round.Programs);
        Assert.Equal(["round"], reducer.Reduce(Program(), ReachabilityRoots.Empty).Keys);
    }

    [Fact]
    public void WhatAReductionFoundIsCutInPlaceOfTheRoundsChanges()
    {
        var round = new Changing("round", () => _recorder.Record("a constant"));
        var cut = new Changing("cut");
        var program = Program();

        Assert.Equal(["cut"], new ContradictionResolvingReducer(round, _pending, cut).Reduce(program, ReachabilityRoots.Empty).Keys);
        Assert.Same(program, Assert.Single(round.Programs));
        Assert.Same(program, Assert.Single(cut.Programs));
        Assert.Null(_pending.Text);
    }

    [Fact]
    public void ACutThatFindsNothingFailsWithTheFirstOfWhatWasFound()
    {
        var reducer = new ContradictionResolvingReducer(new Changing("round"), _pending, EmptyProgramReducer.Instance);
        _recorder.Record("the second by its text");
        _recorder.Record("the first by its text");
        _recorder.Record("the third by its text");

        var failure = Assert.Throws<CompilerException>(() => reducer.Reduce(Program(), ReachabilityRoots.Empty));

        Assert.Equal(new CompilerDiagnostic(DiagnosticCode.CompilerInvariant, "the first by its text"), failure.Diagnostic);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var inner = EmptyProgramReducer.Instance;
        var reducer = new ContradictionResolvingReducer(inner, _pending, inner);

        Assert.Throws<ArgumentNullException>("inner", () => new ContradictionResolvingReducer(null!, _pending, inner));
        Assert.Throws<ArgumentNullException>("pending", () => new ContradictionResolvingReducer(inner, null!, inner));
        Assert.Throws<ArgumentNullException>("cut", () => new ContradictionResolvingReducer(inner, _pending, null!));
        Assert.Throws<ArgumentNullException>("program", () => reducer.Reduce(null!, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>("roots", () => reducer.Reduce(Program(), null!));
        Assert.Throws<ArgumentNullException>("pending", () => new ProgramContradictionRecorder(null!));
        Assert.Throws<ArgumentException>("contradiction", () => _recorder.Record(""));
    }

    private static ReachableProgram Program() => new(null,
        ImmutableDictionary<EntityKey, ManagedMethodBody>.Empty.ToProgramDictionary(), [], [], [], [], [], [],
        ImmutableDictionary<EntityKey, MethodRootMap>.Empty, ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, []);

    private sealed class Changing(string method, Action? found = null) : IReachableProgramReducer
    {
        public List<ReachableProgram> Programs { get; } = [];

        public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
        {
            Programs.Add(program);
            found?.Invoke();
            return ImmutableDictionary<string, CilMethodBody>.Empty.Add(method, Body(Instruction(0, CilOperation.Return)));
        }
    }
}
