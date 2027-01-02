// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.Inlining.ProtectedCallees;

// A call a planner chose resolves with rules of its own, as one that takes a callee with its protected regions; any other
// call resolves as it does everywhere.
internal sealed class PlannedCallInliningResolver(
    IManagedInliningResolver planned,
    IManagedInliningResolver others) : IManagedInliningResolver
{
    private readonly IManagedInliningResolver _planned = planned ?? throw new ArgumentNullException(nameof(planned));
    private readonly IManagedInliningResolver _others = others ?? throw new ArgumentNullException(nameof(others));

    public ManagedInliningPlan? Resolve(ManagedInliningRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return (request.Planned ? _planned : _others).Resolve(request);
    }
}
