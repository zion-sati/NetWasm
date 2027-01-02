// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FreshObjects;

// Forward over the graph, until no block starts from less than before. The method's entry knows nothing, and neither does
// a handler, which any point of its protected block may lead to, nor the target of a leave a finally runs before.
internal sealed class FreshFieldLoadFinder(
    IControlFlowGraphBuilder graphs,
    IExceptionalFlowFinder exceptionalFlow,
    IAddressTakenVariableFinder exposed,
    IFreshObjectTransfer transfer,
    IFreshObjectMerger merger,
    IFreshFieldStateReader fields,
    IFreshValueLoadReader loads) : IFreshFieldLoadFinder
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IExceptionalFlowFinder _exceptionalFlow = exceptionalFlow ?? throw new ArgumentNullException(nameof(exceptionalFlow));
    private readonly IAddressTakenVariableFinder _exposed = exposed ?? throw new ArgumentNullException(nameof(exposed));
    private readonly IFreshObjectTransfer _transfer = transfer ?? throw new ArgumentNullException(nameof(transfer));
    private readonly IFreshObjectMerger _merger = merger ?? throw new ArgumentNullException(nameof(merger));
    private readonly IFreshFieldStateReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IFreshValueLoadReader _loads = loads ?? throw new ArgumentNullException(nameof(loads));

    public IReadOnlyDictionary<int, FreshFieldLoad> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var graph = _graphs.Build(body);
        var flow = _exceptionalFlow.Find(graph);
        var method = new FreshObjectMethod(body, _exposed.Find(body.Instructions));
        var found = new Dictionary<int, FreshFieldLoad>();
        foreach (var (index, entry) in Solve(graph, flow, method))
        {
            var state = entry;
            foreach (var instruction in graph.Blocks[index].Instructions)
            {
                if (instruction.Operation == CilOperation.LoadField &&
                    _loads.Read(body, state, instruction, _fields.Read(state, instruction)) is { } load)
                {
                    found.Add(instruction.Offset, load);
                }
                state = _transfer.Step(method, state, instruction);
            }
        }
        return found;
    }

    private Dictionary<int, FreshObjectState> Solve(ControlFlowGraph graph, ExceptionalFlow flow, FreshObjectMethod method)
    {
        var entries = new Dictionary<int, FreshObjectState> { [graph.Entry.Index] = FreshObjectState.Empty };
        foreach (var handler in flow.Entries) entries[handler] = FreshObjectState.Empty;
        var pending = new Queue<int>(entries.Keys);
        var queued = new HashSet<int>(pending);
        while (pending.TryDequeue(out var block))
        {
            queued.Remove(block);
            var state = entries[block];
            foreach (var instruction in graph.Blocks[block].Instructions) state = _transfer.Step(method, state, instruction);
            foreach (var successor in graph.Successors[block])
            {
                var arriving = flow.FinallyLeaves.Contains((block, successor)) ? FreshObjectState.Empty : state;
                var known = entries.GetValueOrDefault(successor);
                var merged = known is null ? arriving : _merger.Merge(known, arriving);
                if (ReferenceEquals(merged, known)) continue;
                entries[successor] = merged;
                if (queued.Add(successor)) pending.Enqueue(successor);
            }
        }
        return entries;
    }
}
