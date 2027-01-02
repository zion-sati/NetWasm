// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

internal sealed class FieldLoadPlanner(
    IControlFlowGraphBuilder graphs,
    IFieldLoadEffectsFactory effects,
    IExceptionalFlowFinder exceptionalFlow,
    IFieldLoadScanner scanner,
    IFieldLoadReadFinder readFinder,
    IFieldLoadStoreFinder storeFinder,
    IAvailableFieldReadFinder available) : IFieldLoadPlanner
{
    private static readonly HashSet<int> Nothing = [];

    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IFieldLoadEffectsFactory _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly IExceptionalFlowFinder _exceptionalFlow = exceptionalFlow ?? throw new ArgumentNullException(nameof(exceptionalFlow));
    private readonly IFieldLoadScanner _scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));
    private readonly IFieldLoadReadFinder _readFinder = readFinder ?? throw new ArgumentNullException(nameof(readFinder));
    private readonly IFieldLoadStoreFinder _storeFinder = storeFinder ?? throw new ArgumentNullException(nameof(storeFinder));
    private readonly IAvailableFieldReadFinder _available = available ?? throw new ArgumentNullException(nameof(available));

    public FieldLoadPlan Plan(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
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
        if (!reads.Values.Any(read => accesses[read.Key] > 1)) return new(body, reads, stores, Nothing);

        var keys = new FieldLoadKeys(accesses.Keys);
        // The key each read or store makes available, by instruction index.
        var made = reads.ToDictionary(static pair => pair.Key, pair => keys.NumberOf(pair.Value.Key));
        foreach (var (index, key) in stores) made.Add(index, keys.NumberOf(key));
        return new(body, reads, stores, _available.Find(graph, flow, body.Instructions, _effects.Create(body),
            FieldLoadAvailability.None(keys), made, reads.Keys));
    }
}
