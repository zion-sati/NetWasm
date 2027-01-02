// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.CallLifetimes.Planning;

namespace NetWasm.Compiler.Wasm.Emission.CallLifetimes;

internal sealed class ScalarCallLifetimePlanner(
    IScalarCandidateFinder candidates,
    ILoopedBodyFinder loops,
    ICallLifetimeFlowSolver flow,
    ICallLocalFinder callLocals) : IScalarCallLifetimePlanner
{
    private readonly IScalarCandidateFinder _candidates =
        candidates ?? throw new ArgumentNullException(nameof(candidates));
    private readonly ILoopedBodyFinder _loops =
        loops ?? throw new ArgumentNullException(nameof(loops));
    private readonly ICallLifetimeFlowSolver _flow =
        flow ?? throw new ArgumentNullException(nameof(flow));
    private readonly ICallLocalFinder _callLocals =
        callLocals ?? throw new ArgumentNullException(nameof(callLocals));

    public ScalarCallLifetimePlan Plan(StructuredMethod method, ScalarCallPreservationPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (policy == ScalarCallPreservationPolicy.Disabled || !method.ExceptionGroups.IsEmpty)
        {
            return ScalarCallLifetimePlan.Empty;
        }

        var header = method.Header;
        var candidates = _candidates.Find(header, policy);
        if (candidates.IsEmpty || _loops.Find(header) is not { } body)
        {
            return ScalarCallLifetimePlan.Empty;
        }

        var calls = _callLocals.Find(body, candidates, _flow.Solve(body, candidates));
        return calls.IsEmpty ? ScalarCallLifetimePlan.Empty : new(calls);
    }
}
