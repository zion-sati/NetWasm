// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

/// <summary>Every argument of a method a patch may replace: its next body may take the address of any.</summary>
internal sealed class ReplaceableMethodArgumentFinder(
    IReplaceableMethodClassifier methods,
    IByRefArgumentFinder inner) : IByRefArgumentFinder
{
    private readonly IReplaceableMethodClassifier _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IByRefArgumentFinder _inner = inner ?? throw new ArgumentNullException(nameof(inner));

    public ImmutableHashSet<int> Find(ManagedMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return _methods.IsReplaceable(method.Method.Definition)
            ? [.. Enumerable.Range(0, method.Method.ArgumentCount)]
            : _inner.Find(method);
    }
}
