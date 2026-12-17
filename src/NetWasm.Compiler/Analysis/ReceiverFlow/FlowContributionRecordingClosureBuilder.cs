// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

/// <summary>
/// Records what each analyzed method gives the receiver flow in its contribution (IMethodFlowContributionRecorder) once,
/// on the program the closure finally builds: a reducing closure builds a program each round, and only the last round's
/// is the compile's. The fingerprints it reads are those the closure's engine took, which the rounds after the first only
/// add to as they apply bodies, so the last program's contributions are what recording each round's gave.
/// </summary>
internal sealed class FlowContributionRecordingClosureBuilder(
    IReachabilityClosureBuilder inner,
    IMethodFlowContributionRecorder contributions,
    IAnalysisStepRecorder steps) : IReachabilityClosureBuilder
{
    private readonly IReachabilityClosureBuilder _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IMethodFlowContributionRecorder _contributions =
        contributions ?? throw new ArgumentNullException(nameof(contributions));
    private readonly IAnalysisStepRecorder _steps = steps ?? throw new ArgumentNullException(nameof(steps));

    public ReachableProgram Build(MethodDefinitionModel? entryPoint, IEnumerable<ProgramExport> requestedExports,
        ReachabilityRoots? roots = null, ImmutableDictionary<string, CilMethodBody>? rewrittenBodies = null)
    {
        var program = _inner.Build(entryPoint, requestedExports, roots, rewrittenBodies);
        return _steps.Record("flow contributions", () => _contributions.Record(program));
    }
}
