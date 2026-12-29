// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.BoxedLocals;

// The locals that hold nothing but their boxes and null, and never null at a call.
internal sealed class BoxedLocalFinder(
    IBoxedLocalReader locals,
    INonFallthroughEntryFinder entries,
    ILocalUseReader uses,
    INonNullBodyFlow nonNull) : IBoxedLocalFinder
{
    private readonly IBoxedLocalReader _locals = locals ?? throw new ArgumentNullException(nameof(locals));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly ILocalUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly INonNullBodyFlow _nonNull = nonNull ?? throw new ArgumentNullException(nameof(nonNull));

    public ImmutableArray<BoxedLocal> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.MethodInstance is not { } method || !body.Instructions.Any(static instruction => instruction.Operation == CilOperation.Box)) return [];
        var entered = _entries.Find(body);
        var found = _uses.Read(body)
            .Where(pair => !body.PinnedLocals.Contains(pair.Key) && body.Locals[pair.Key] == CliValueKind.ManagedReference && pair.Value.Addresses.IsEmpty)
            .OrderBy(static pair => pair.Key)
            .Select(pair => _locals.Read(body.Instructions, entered, pair.Key, pair.Value)).OfType<BoxedLocal>().Where(static local => local.Others.IsEmpty).ToArray();
        if (found.Length == 0) return [];
        var proven = _nonNull.Solve(body, method).ProvenReceivers.ToHashSet();
        return [.. found.Where(local => local.Calls.All(call => proven.Contains(body.Instructions[call.Load + 1].Offset)))];
    }
}
