// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

/// <summary>
/// Decorator: answers each type's finalizer once. A type's finalizer follows from its metadata alone, and the closure
/// asks for it at every allocation of every build: walking the base types and scanning their methods each time took
/// 3.4 s of the issue-253 SampleApp's closure drains on the i7. Safe to share between threads.
/// </summary>
internal sealed class CachingFinalizerResolver(IFinalizerResolver inner) : IFinalizerResolver
{
    private readonly IFinalizerResolver _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly ConcurrentDictionary<CliTypeIdentity, MethodInstanceModel?> _finalizers = new();

    public MethodInstanceModel? Resolve(CliTypeIdentity allocatedType)
    {
        ArgumentNullException.ThrowIfNull(allocatedType);
        return _finalizers.TryGetValue(allocatedType, out var finalizer)
            ? finalizer
            : _finalizers.GetOrAdd(allocatedType, _inner.Resolve(allocatedType));
    }
}
