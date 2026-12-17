// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;

namespace NetWasm.Compiler.Analysis.Constants;

// A reduction whose every run is an analysis step of its own, so the diagnostic log gives each reduction's time in
// each round, beside the round's whole reduction step.
internal sealed class RecordedProgramReducer(string step, IReachableProgramReducer reducer, IAnalysisStepRecorder steps)
    : IReachableProgramReducer
{
    private readonly string _step = step ?? throw new ArgumentNullException(nameof(step));
    private readonly IReachableProgramReducer _reducer = reducer ?? throw new ArgumentNullException(nameof(reducer));
    private readonly IAnalysisStepRecorder _steps = steps ?? throw new ArgumentNullException(nameof(steps));

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots) =>
        _steps.Record(_step, () => _reducer.Reduce(program, roots));
}
