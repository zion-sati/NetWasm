// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

internal interface IByReferenceAddressHolders
{
    // The by-reference locals whose every load reads the address their one store wrote, each with that store's index.
    IReadOnlyDictionary<int, int> Find(CilMethodBody body, ControlFlowGraph graph);
}

// A by-reference local stored once and loaded only where that store has run, as an inlined call's spill of a receiver
// or a ref argument leaves one (`ref readonly var span = ref _span` before the inlined indexer), holds the address it
// stored at each load: the store comes first and dominates every load, and nothing takes the local's address or pins
// it. A handler's first block dominates only itself, so a load in the handler of a try that stores the local is not
// dominated by that store, which the throw may have skipped.
internal sealed class ByReferenceAddressHolders(IControlFlowDominanceAnalyzer dominance) : IByReferenceAddressHolders
{
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));

    public IReadOnlyDictionary<int, int> Find(CilMethodBody body, ControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(graph);
        var uses = new Dictionary<int, Uses>();
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            if (body.Instructions[index] is not
                {
                    Operation: CilOperation.StoreLocal or CilOperation.LoadLocal or CilOperation.LoadLocalAddress,
                    Operand: CilOperand.Index { Value: var local },
                } instruction ||
                body.LocalSignatureTypes[local].Shape != CliTypeShape.ManagedByReference)
            {
                continue;
            }
            if (!uses.TryGetValue(local, out var use)) uses[local] = use = new();
            if (instruction.Operation == CilOperation.StoreLocal) use.Stores.Add(index);
            else if (instruction.Operation == CilOperation.LoadLocal) use.Loads.Add(index);
            else use.Addressed = true;
        }
        var holders = new Dictionary<int, int>();
        Dictionary<int, int>? blocks = null;
        DominatorTree? dominators = null;
        foreach (var (local, use) in uses)
        {
            if (use.Addressed || use.Stores.Count != 1 || body.PinnedLocals.Contains(local)) continue;
            // Each instruction's block, by offset; blocks partition the body.
            blocks ??= graph.Blocks
                .SelectMany(block => block.Instructions.Select(instruction => (instruction.Offset, block.Index)))
                .ToDictionary(pair => pair.Offset, pair => pair.Index);
            dominators ??= _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
            var store = use.Stores[0];
            var storeBlock = blocks[body.Instructions[store].Offset];
            if (use.Loads.TrueForAll(load => load > store &&
                    blocks[body.Instructions[load].Offset] is var loadBlock &&
                    (loadBlock == storeBlock ||
                        dominators.TryGetValue(loadBlock, out var loadDominators) && loadDominators.Contains(storeBlock))))
            {
                holders[local] = store;
            }
        }
        return holders;
    }

    private sealed class Uses
    {
        public List<int> Stores { get; } = [];

        public List<int> Loads { get; } = [];

        public bool Addressed { get; set; }
    }
}
