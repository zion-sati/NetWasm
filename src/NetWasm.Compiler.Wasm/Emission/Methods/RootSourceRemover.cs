// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal sealed class RootSourceRemover(IRootSlotAllocator slots) : IRootSourceRemover
{
    private readonly IRootSlotAllocator _slots = slots ?? throw new ArgumentNullException(nameof(slots));

    public MethodRootMap Remove(MethodRootMap roots, Func<int, RootSource, bool> unrooted)
    {
        ArgumentNullException.ThrowIfNull(roots);
        ArgumentNullException.ThrowIfNull(unrooted);
        var safepoints = roots.Safepoints.ToImmutableDictionary(
            pair => pair.Key,
            pair => pair.Value with
            {
                Roots = [.. pair.Value.Roots.Where(source => !unrooted(pair.Key, source))],
                ConstructorCallRoots = [.. pair.Value.ConstructorCallRoots.Where(source => !unrooted(pair.Key, source))],
            });
        return roots with
        {
            Slots = _slots.Allocate([.. safepoints.Values.OrderBy(safepoint => safepoint.IlOffset)]),
            Safepoints = safepoints,
        };
    }
}
