// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// Keeps each method's flow while its body and what its calls' references come from stay the same. Several reductions
// solve every body in every round, and most rounds change few: on an application of 115,000 methods at O3 they solved
// them in 14 rounds, of which 11 rewrote under 1% of the bodies. With verifies (the compile's VerifyRoundReuse), every
// flow kept is checked against a fresh one.
internal sealed class RememberingNonNullValueFlow(INonNullValueFlow flow, IReferenceCallSourceReader sources, bool verifies = false)
    : INonNullValueFlow
{
    private readonly INonNullValueFlow _flow = flow ?? throw new ArgumentNullException(nameof(flow));
    private readonly IReferenceCallSourceReader _sources = sources ?? throw new ArgumentNullException(nameof(sources));

    // By the method's canonical name: its last body's.
    private readonly ConcurrentDictionary<string, Solved> _solved = new(StringComparer.Ordinal);

    public NonNullFlow Solve(ManagedMethodBody method, IReadOnlyDictionary<string, DispatchCallSiteModel> sites)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(sites);
        var name = method.Method.CanonicalName;
        var known = _solved.TryGetValue(name, out var last) && ReferenceEquals(last.Method, method) ? last : null;
        var sources = _sources.Read(method, sites, known?.Sources);
        if (known is not null && ReferenceEquals(sources, known.Sources))
        {
            if (verifies && !known.Flow.Matches(_flow.Solve(method, sites)))
                throw new InvalidOperationException($"the references kept for {name} differ from those solved again");
            return known.Flow;
        }
        var flow = _flow.Solve(method, sites);
        _solved[name] = new(method, sources, flow);
        return flow;
    }

    private sealed record Solved(ManagedMethodBody Method, ReferenceCallSources Sources, NonNullFlow Flow);
}
