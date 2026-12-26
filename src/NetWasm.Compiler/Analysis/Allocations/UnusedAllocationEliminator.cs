// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using System;
using System.Linq;

namespace NetWasm.Compiler.Analysis.Allocations;

// Inlining leaves values nothing reads: a receiver spilled for a callee that never touches it, or the object allocated only to
// make that call. A store to a local that is never read becomes a pop, a pure push that is popped disappears, and so does an
// allocation whose constructor only initializes the new object, when no finalizer could observe it and no constructor in its
// chain runs a static constructor first (ECMA-335 I.8.9.5). .NET's JIT removes such allocations once escape analysis proves
// them unused. Each pass can expose another, so they repeat until neither changes anything.
internal sealed class UnusedAllocationEliminator(
    IUnreadStoreRewriter unreadStores,
    IUnusedPushRewriter unusedPushes,
    IMethodRewriteRule unusedConstructions,
    INonFallthroughEntryFinder entries,
    bool enabled) : IMethodSpecializer
{
    private readonly IUnreadStoreRewriter _unreadStores = unreadStores ?? throw new ArgumentNullException(nameof(unreadStores));
    private readonly IUnusedPushRewriter _unusedPushes = unusedPushes ?? throw new ArgumentNullException(nameof(unusedPushes));
    private readonly IMethodRewriteRule _unusedConstructions = unusedConstructions ??
        throw new ArgumentNullException(nameof(unusedConstructions));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled)
        {
            return body;
        }
        // Each construction dropped leaves one object fewer to make, so these end too.
        var swept = Sweep(body);
        while (_unusedConstructions.Rewrite(swept) is var dropped && !ReferenceEquals(dropped, swept))
        {
            swept = Sweep(dropped);
        }
        return swept;
    }

    private CilMethodBody Sweep(CilMethodBody body)
    {
        var instructions = body.Instructions.ToArray();
        var entries = _entries.Find(body);
        var changed = false;
        // Each pass removes at least one instruction, so the passes end.
        for (var progress = true; progress;)
        {
            var stored = _unreadStores.Rewrite(instructions);
            var pushed = _unusedPushes.Rewrite(instructions, entries);
            progress = stored | pushed;
            changed |= progress;
        }
        return changed ? body with { Instructions = [.. instructions] } : body;
    }
}
