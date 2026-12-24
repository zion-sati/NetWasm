// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection;

/// <summary>A method a patch may replace returns after collecting, whatever its body does now, since its next one may.</summary>
internal sealed class ReplaceableMethodReturnPathAnalyzer(
    IReplaceableMethodClassifier methods,
    ICollectionReturnPathAnalyzer inner) : ICollectionReturnPathAnalyzer
{
    private readonly IReplaceableMethodClassifier _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ICollectionReturnPathAnalyzer _inner = inner ?? throw new ArgumentNullException(nameof(inner));

    public CollectionReturnPaths Analyze(ManagedMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var paths = _inner.Analyze(method);
        return _methods.IsReplaceable(method.Method.Definition) ? paths with { ReturnsAfterRaising = true } : paths;
    }
}
