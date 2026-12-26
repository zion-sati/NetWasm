// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// Roslyn reuses one local for the enumerators of successive loops and inlining copies the receiver into a local per
// call, so a local may hold an older object, whose fields the field locals no longer hold. Each load's object is followed
// back to the allocations that made it, over the blocks it lives through alone, so an object costs what lies between it and
// its uses, however long the method. One older object, or none, on any way to a load is enough to refuse, and so are two
// allocations' at a block where ways to it meet.
internal sealed class ObjectFreshnessProver(
    IObjectStoreReader stores,
    ILocalOriginFinder locals,
    IBlockOriginFinder blocks,
    IOriginAgreementVerifier agreement) : IObjectFreshnessProver
{
    private readonly IObjectStoreReader _stores = stores ?? throw new ArgumentNullException(nameof(stores));
    private readonly ILocalOriginFinder _locals = locals ?? throw new ArgumentNullException(nameof(locals));
    private readonly IBlockOriginFinder _blocks = blocks ?? throw new ArgumentNullException(nameof(blocks));
    private readonly IOriginAgreementVerifier _agreement = agreement ?? throw new ArgumentNullException(nameof(agreement));

    public bool Proves(ObjectReplacementMethod method, ImmutableArray<ReplaceableAllocation> allocations, IReadOnlySet<int> locals,
        ImmutableArray<ObjectUse> uses)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(locals);
        var stores = _stores.Read(method, allocations, locals);
        var origins = new Dictionary<BlockLocal, ImmutableArray<LocalOrigin>>();
        var pending = new Stack<LocalOrigin?>(uses
            .Where(use => method.EntryStacks.ContainsKey(method.Body.Instructions[use.Load].Offset))
            .Select(use => _locals.Find(stores, method.Blocks[use.Load], use.Load,
                ((CilOperand.Index)method.Body.Instructions[use.Load].Operand).Value)));
        while (pending.TryPop(out var next))
        {
            if (next is not { } origin) return false;
            if (origin.Allocation is not null || origins.ContainsKey(origin.Start)) continue;
            var found = _blocks.Find(method, stores, origin.Start);
            origins.Add(origin.Start, [.. found.OfType<LocalOrigin>()]);
            foreach (var from in found) pending.Push(from);
        }

        return _agreement.Verify(origins);
    }
}
