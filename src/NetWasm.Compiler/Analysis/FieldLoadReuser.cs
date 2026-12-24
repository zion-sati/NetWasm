// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IFieldLoadReuser
{
    CilMethodBody Rewrite(CilMethodBody body);
}

// A field read again while it still holds the value an earlier read found
// takes that value from a local instead: `this._m[this._j] = k` after
// `this._m[this._i] - this._m[this._j]` reads _m and _j once. The read is a
// local or argument's field (`ldloc s; ldfld f`) or a static field, of a value
// that is no struct. It is available where every path to it reads it after
// the last thing that could change it: a store to the field of any object, a
// store to the slot, a call other than a pure Math one, a store through an
// address, for a value type's field read through a slot holding a managed
// pointer, a store of a whole value the pointer may point into (an array
// element, a field, a static or an address-taken slot: FieldLoadEffect.
// Overwrites), or, for statics, a first access to another type's statics, whose
// initializer may run. Slots whose address the method takes and fields whose
// address it takes are left alone. A handler or filter begins knowing nothing
// available, as does the target of a leave out of a finally, whose stores and
// calls the graph's edge skips (ExceptionalFlowFinder), and a filter's reads,
// which run in a funclet with locals of its own, are neither reused nor kept.
// A store makes the value it stores available as a read does, when its object
// is a slot's (`this.length = at + 1; ... this.length`) or the field is
// static, and the field holds the stored value unchanged: a 4- or 8-byte
// integer, a native integer or pointer, or a reference. Every read or store of
// a field that a later read reuses keeps its value in the field's local, and
// the reuse loads the local.
internal sealed class FieldLoadReuser(
    IControlFlowGraphBuilder graphs,
    IFieldLoadEffectsFactory effects,
    IExceptionalFlowFinder exceptionalFlow,
    IFieldLoadScanner scanner,
    IFieldLoadReadFinder readFinder,
    IFieldLoadStoreFinder storeFinder,
    IAvailableFieldReadFinder available,
    IFieldLoadCacheWriter writer,
    bool enabled) : IFieldLoadReuser
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IFieldLoadEffectsFactory _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly IExceptionalFlowFinder _exceptionalFlow = exceptionalFlow ?? throw new ArgumentNullException(nameof(exceptionalFlow));
    private readonly IFieldLoadScanner _scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));
    private readonly IFieldLoadReadFinder _readFinder = readFinder ?? throw new ArgumentNullException(nameof(readFinder));
    private readonly IFieldLoadStoreFinder _storeFinder = storeFinder ?? throw new ArgumentNullException(nameof(storeFinder));
    private readonly IAvailableFieldReadFinder _available = available ?? throw new ArgumentNullException(nameof(available));
    private readonly IFieldLoadCacheWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled) return body;
        var graph = _graphs.Build(body);
        var flow = _exceptionalFlow.Find(graph);
        var scan = _scanner.Scan(body, graph, flow);
        var reads = _readFinder.Find(body, scan);
        var stores = _storeFinder.Find(body, scan);
        // Nothing to reuse unless some read's field is read or stored once more.
        var accesses = new Dictionary<FieldLoadKey, int>();
        foreach (var key in reads.Values.Select(static read => read.Key).Concat(stores.Values))
        {
            accesses[key] = accesses.GetValueOrDefault(key) + 1;
        }
        var readKeys = reads.Values.Select(static read => read.Key).ToHashSet();
        if (!accesses.Any(access => access.Value > 1 && readKeys.Contains(access.Key)))
        {
            return body;
        }

        var keys = new FieldLoadKeys(accesses.Keys);
        // The key each read or store makes available, by instruction index.
        var made = reads.ToDictionary(static pair => pair.Key, pair => keys.NumberOf(pair.Value.Key));
        foreach (var (index, key) in stores) made.Add(index, keys.NumberOf(key));
        var reused = _available.Find(graph, flow, body.Instructions, _effects.Create(body), FieldLoadAvailability.None(keys),
            made, reads.Keys);
        return reused.Count == 0 ? body : _writer.Write(body, reads, stores, reused);
    }
}
