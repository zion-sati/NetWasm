// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Analysis.Loops.SpanLengths;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// The entry then tests both ends of the loop against the span's own length, and a loop that would pass it runs as it was.
internal sealed class UncertainReadChecker : IUncertainReadChecker
{
    public GuardedBody? Check(GuardedBody body, ISpanLengths lengths)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(lengths);
        var checks = body.Checks.ToList();
        foreach (var element in body.Uncertain)
        {
            if (lengths.Of(element) is not { } length) return null;
            if (!checks.Any(check => check.Offset == element.Offset && ElementwiseCil.SameArray(check.Length, length))) checks.Add(new Check(element.Offset, length));
        }
        return body with { Checks = checks };
    }
}
