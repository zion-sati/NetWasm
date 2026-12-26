// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;

namespace NetWasm.Compiler.Analysis.ValueSets.Cuts;

// Checks the program the reductions settled on.
internal sealed class WithheldCodeVerifyingClosureBuilder(
    IReachabilityClosureBuilder inner,
    IWithheldCodeVerifier verifier,
    IAnalysisStepRecorder steps) : IReachabilityClosureBuilder
{
    private readonly IReachabilityClosureBuilder _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IWithheldCodeVerifier _verifier = verifier ?? throw new ArgumentNullException(nameof(verifier));
    private readonly IAnalysisStepRecorder _steps = steps ?? throw new ArgumentNullException(nameof(steps));

    public ReachableProgram Build(MethodDefinitionModel? entryPoint, IEnumerable<ProgramExport> requestedExports,
        ReachabilityRoots? roots = null, ImmutableDictionary<string, CilMethodBody>? rewrittenBodies = null)
    {
        var program = _inner.Build(entryPoint, requestedExports, roots, rewrittenBodies);
        return _steps.Record("left out code check", () =>
        {
            _verifier.Verify(program, roots ?? ReachabilityRoots.Empty);
            return program;
        });
    }
}
