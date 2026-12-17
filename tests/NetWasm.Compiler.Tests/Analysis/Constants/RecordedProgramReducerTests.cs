// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

// A recorded reduction runs as a step of its own and returns what the reduction returns.
public sealed class RecordedProgramReducerTests
{
    [Fact]
    public void RunsTheReductionAsANamedStep()
    {
        var method = ConstantArgumentProgramReducerTests.Managed();
        var program = ConstantArgumentProgramReducerTests.Program(method);
        var changes = ImmutableDictionary<string, CilMethodBody>.Empty.Add(method.Method.CanonicalName, method.Body);
        var steps = new RecordingAnalysisSteps();

        var reduced = new RecordedProgramReducer("reduction Example", new FixedReducer(changes), steps)
            .Reduce(program, ReachabilityRoots.Empty);

        Assert.Same(changes, reduced);
        Assert.Equal(["reduction Example"], steps.Steps);
    }

    [Fact]
    public void RejectsMissingParts()
    {
        var reducer = new FixedReducer(ImmutableDictionary<string, CilMethodBody>.Empty);
        var steps = new RecordingAnalysisSteps();

        Assert.Throws<ArgumentNullException>(() => new RecordedProgramReducer(null!, reducer, steps));
        Assert.Throws<ArgumentNullException>(() => new RecordedProgramReducer("step", null!, steps));
        Assert.Throws<ArgumentNullException>(() => new RecordedProgramReducer("step", reducer, null!));
    }

    private sealed class FixedReducer(ImmutableDictionary<string, CilMethodBody> changes) : IReachableProgramReducer
    {
        public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots) => changes;
    }
}
