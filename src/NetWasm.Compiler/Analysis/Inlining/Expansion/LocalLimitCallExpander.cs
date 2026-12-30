// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

// Keeps each method far below engine local limits, as .NET's JIT stops inlining into a method once it has 90% of the 1,024
// locals it tracks (lvaHaveManyLocals); ManagedInliningBudget bounds its instructions.
internal sealed class LocalLimitCallExpander(ICallExpander inner) : ICallExpander
{
    internal const int MaximumLocals = 1024;

    private readonly ICallExpander _inner = inner ?? throw new ArgumentNullException(nameof(inner));

    public CallExpansion? Expand(InliningCaller caller, int call, ManagedInliningPlan plan, InliningOutput output)
    {
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(output);
        // One more than its arguments and locals: a constructor's object.
        return output.Locals.Count + plan.Method.GetArgumentTypes().Length + plan.Body.Locals.Length + 1 > MaximumLocals
            ? null
            : _inner.Expand(caller, call, plan, output);
    }
}
