// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

/// <summary>
/// A method a patch may replace writes, keeps and returns every argument that may be an address, since its next body may;
/// it calls nothing its effects are read from.
/// </summary>
internal sealed class ReplaceableMethodBodyAnalyzer(
    IReplaceableMethodClassifier methods,
    IByRefBodyAnalyzer inner) : IByRefBodyAnalyzer
{
    private readonly IReplaceableMethodClassifier _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IByRefBodyAnalyzer _inner = inner ?? throw new ArgumentNullException(nameof(inner));

    public ByRefBodyEffects Analyze(ByRefBodyRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _methods.IsReplaceable(request.Method.Method.Definition)
            ? new(new(request.Candidates, request.Candidates, request.Candidates), ImmutableHashSet<string>.Empty)
            : _inner.Analyze(request);
    }
}
