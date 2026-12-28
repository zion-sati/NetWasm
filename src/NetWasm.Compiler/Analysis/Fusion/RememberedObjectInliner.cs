// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.CompilerServices;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// A fusion that gains nothing is followed by a look at the paths of the same body, which begins with the same calls.
internal sealed class RememberedObjectInliner(IPassedObjectInliner objects) : IPassedObjectInliner
{
    private readonly IPassedObjectInliner _objects = objects ?? throw new ArgumentNullException(nameof(objects));
    private readonly ConditionalWeakTable<CilMethodBody, Result> _results = [];

    public PassedObjectInlining Inline(MethodInstanceModel method, CilMethodBody body, int maximumInstructions, int maximumDepth)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(body);
        if (_results.TryGetValue(body, out var known) &&
            known.MaximumInstructions == maximumInstructions && known.MaximumDepth == maximumDepth)
        {
            return known.Inlining;
        }

        var inlining = _objects.Inline(method, body, maximumInstructions, maximumDepth);
        _results.AddOrUpdate(body, new(maximumInstructions, maximumDepth, inlining));
        return inlining;
    }

    private sealed record Result(int MaximumInstructions, int MaximumDepth, PassedObjectInlining Inlining);
}
