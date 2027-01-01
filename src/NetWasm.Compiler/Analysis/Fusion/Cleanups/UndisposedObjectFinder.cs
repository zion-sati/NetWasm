// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Fusion.ReusedLocals;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

// Each load that may find the object finds no other, or is in a finally that only disposes what the local holds, where the
// object has nothing to dispose of: `if (enumerator != null) enumerator.Dispose()`. A new object of the same class made at another
// place, whose loads are the same ones, goes with it: the last source of a query starts in one place after an empty source and in
// another after one that ended.
internal sealed class UndisposedObjectFinder(
    ILocalUseReader uses,
    INewObjectLocalFinder made,
    INonFallthroughEntryFinder entries,
    IEmptyCleanupClassifier cleanups,
    IControlFlowGraphBuilder graphs,
    IReachingStores reaching,
    IStoreWebFinder webs) : IUndisposedObjectFinder
{
    private readonly ILocalUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly INewObjectLocalFinder _made = made ?? throw new ArgumentNullException(nameof(made));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IEmptyCleanupClassifier _cleanups = cleanups ?? throw new ArgumentNullException(nameof(cleanups));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IReachingStores _reaching = reaching ?? throw new ArgumentNullException(nameof(reaching));
    private readonly IStoreWebFinder _webs = webs ?? throw new ArgumentNullException(nameof(webs));

    public ImmutableArray<UndisposedObject> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // A filter runs before the handlers inside the block it belongs to.
        if (body.ExceptionRegions.IsEmpty || body.ExceptionRegions.Any(static region => region.Kind == CilExceptionRegionKind.Filter)) return [];
        var disposals = body.ExceptionRegions.Select(region => Disposal(body, region)).OfType<(int Local, int Test, int Receiver)>().ToLookup(static disposal => disposal.Local);
        if (disposals.Count == 0) return [];
        var instructions = body.Instructions;
        var uses = _uses.Read(body);
        var made = _made.Find(body);
        var entered = _entries.Find(body);
        var stores =
            (from disposal in disposals
             let use = uses[disposal.Key]
             where use.Addresses.IsEmpty
             let held = use.Stores.Where(store => entered.Contains(instructions[store].Offset) || instructions[store - 1].Operation != CilOperation.LoadNull).ToArray()
             // One that is held or null is NullOrObjectLocalRewriter's.
             where held.Length > 1
             from store in held
             where !entered.Contains(instructions[store].Offset)
             let type = instructions[store - 1] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var source } }
                 ? made.GetValueOrDefault(source)
                 : null
             where type is not null && disposal.All(place => _cleanups.IsEmpty(instructions[place.Receiver + 1], type))
             select (Local: disposal.Key, Store: store, Type: type)).ToLookup(static store => store.Local);
        return stores.Count != 0 && _reaching.Resolve(_graphs.Build(body), stores.Select(static local => local.Key).ToHashSet()) is { } found
            ? [.. stores.SelectMany(Read).OrderBy(static held => held.Stores[0])]
            : [];

        IEnumerable<UndisposedObject> Read(IGrouping<int, (int Local, int Store, CliTypeIdentity Type)> local)
        {
            var classes = local.ToDictionary(static store => store.Store, static store => store.Type);
            var disposing = disposals[local.Key].SelectMany(static place => (int[])[place.Test, place.Receiver]).ToHashSet();
            var use = uses[local.Key] with { Loads = [.. uses[local.Key].Loads.Where(load => !disposing.Contains(load))] };
            return _webs.Find(instructions, use, found)
                .Where(web => !web.ReadsStart && !web.Loads.IsEmpty && web.Stores.All(classes.ContainsKey) && web.Stores.Select(store => classes[store]).Distinct().Count() == 1)
                .Select(web => new UndisposedObject(local.Key, web.Stores, web.Loads));
        }
    }

    // The local a finally disposes unless it is null, and does nothing else, with its two loads.
    private static (int Local, int Test, int Receiver)? Disposal(CilMethodBody body, CilExceptionRegion region)
    {
        if (region.Kind != CilExceptionRegionKind.Finally) return null;
        var start = CilInstructionIndex.At(body.Instructions, region.HandlerOffset);
        var code = new List<int>();
        for (var index = start; index < body.Instructions.Length && region.Handles(body.Instructions[index].Offset); index++)
        {
            if (body.Instructions[index].Operation == CilOperation.Nop) continue;
            if (code.Count == 5) return null;
            code.Add(index);
        }
        return code.Select(index => body.Instructions[index]).ToArray() is
            [
            { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var tested } },
            { Operation: CilOperation.BranchIfFalse, Operand: CilOperand.BranchTarget { Offset: var target } },
            { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var disposed } },
            { Operation: CilOperation.CallVirtual, Offset: var call },
            { Operation: CilOperation.EndFinally },
            ] && tested == disposed && target > call
                ? (tested, code[0], code[2])
                : null;
    }
}
