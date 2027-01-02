// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.BoxedLocals;

// The locals that hold a box on some paths and another object on others: the enumerator of a List, or the one every empty
// collection shares. A call on null stays one, so none needs a proof.
internal sealed class ChosenBoxFinder(IBoxedLocalReader locals, INonFallthroughEntryFinder entries, ILocalUseReader uses) : IBoxedLocalFinder
{
    private readonly IBoxedLocalReader _locals = locals ?? throw new ArgumentNullException(nameof(locals));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly ILocalUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));

    public ImmutableArray<BoxedLocal> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!body.Instructions.Any(static instruction => instruction.Operation == CilOperation.Box)) return [];
        var entered = _entries.Find(body);
        return
        [
            .. _uses.Read(body)
                .Where(pair => !body.PinnedLocals.Contains(pair.Key) && body.Locals[pair.Key] == CliValueKind.ManagedReference && pair.Value.Addresses.IsEmpty)
                .OrderBy(static pair => pair.Key)
                .Select(pair => _locals.Read(body.Instructions, entered, pair.Key, pair.Value)).OfType<BoxedLocal>().Where(static local => !local.Others.IsEmpty),
        ];
    }
}
