// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis;

internal interface IInitializedStaticAccessProver
{
    CilMethodBody Rewrite(CilMethodBody body);
}

// A static field access finds its type initialized where an access of the same type ran before it on every path: an
// earlier one in its block, or any in a block that dominates its block. That access either initialized the type or
// threw, and a throw never reaches the later one in normal flow. A handler or filter's first block roots the dominance,
// so nothing an access in a protected block did reaches a handler, where the type may have failed to initialize and
// each access must throw again. The proof names the accesses by offset (ArrayBoundsProof.InitializedOffsets), so it
// runs after every pass that changes the instructions, and the emitter and the root and allocation analyses read it.
//
// Cost: one walk of the dominator tree and of each block's instructions, with a count per type on the tree path.
internal sealed class InitializedStaticAccessProver(
    IControlFlowGraphBuilder graphs,
    IControlFlowDominanceAnalyzer dominance,
    IStaticFieldAccessClassifier accesses,
    IStaticFieldOwnerReader owners,
    bool enabled) : IInitializedStaticAccessProver
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ??
        throw new ArgumentNullException(nameof(dominance));
    private readonly IStaticFieldAccessClassifier _accesses = accesses ?? throw new ArgumentNullException(nameof(accesses));
    private readonly IStaticFieldOwnerReader _owners = owners ?? throw new ArgumentNullException(nameof(owners));

    // On where the settings move class-init checks to the entry and ahead of loops (BeforeFieldInitEntryInitializer).
    internal static InitializedStaticAccessProver Create(
        IControlFlowGraphBuilder graphs,
        IControlFlowDominanceAnalyzer dominance,
        IStaticFieldAccessClassifier accesses,
        IStaticFieldOwnerReader owners,
        WasmOptimizationSettings settings) =>
        new(graphs, dominance, accesses, owners,
            settings.StaticInitializationHoisting == StaticInitializationHoistingPolicy.MethodEntry);

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled) return body;
        var owners = new Dictionary<int, (EntityKey, CliTypeIdentity?)>();
        var counts = new Dictionary<(EntityKey, CliTypeIdentity?), int>();
        foreach (var instruction in body.Instructions.Where(_accesses.Classify))
        {
            var key = _owners.Read(instruction).InitializationKey;
            owners[instruction.Offset] = key;
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }
        // Only a type accessed twice can have an access another runs before.
        if (!counts.Values.Any(static count => count > 1)) return body;

        var graph = _graphs.Build(body);
        var tree = _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        var children = new Dictionary<int, List<int>>();
        var roots = new List<int>();
        foreach (var block in graph.Blocks.Select(static block => block.Index).Where(tree.Contains))
        {
            if (tree.ImmediateDominator(block) is not { } parent) roots.Add(block);
            else if (children.TryGetValue(parent, out var list)) list.Add(block);
            else children[parent] = [block];
        }

        // How many blocks on the tree path to the current block access each type.
        var accessedAbove = new Dictionary<(EntityKey, CliTypeIdentity?), int>();
        var proven = ImmutableHashSet.CreateBuilder<int>();
        var pending = new Stack<(int Block, HashSet<(EntityKey, CliTypeIdentity?)>? Accessed)>();
        foreach (var root in roots) pending.Push((root, null));
        while (pending.TryPop(out var visit))
        {
            if (visit.Accessed is { } leaving)
            {
                foreach (var key in leaving) accessedAbove[key]--;
                continue;
            }
            var accessed = new HashSet<(EntityKey, CliTypeIdentity?)>();
            foreach (var instruction in graph.GetBlock(visit.Block).Instructions)
            {
                if (owners.TryGetValue(instruction.Offset, out var key) &&
                    (accessedAbove.GetValueOrDefault(key) > 0 || !accessed.Add(key)))
                {
                    proven.Add(instruction.Offset);
                }
            }
            foreach (var key in accessed) accessedAbove[key] = accessedAbove.GetValueOrDefault(key) + 1;
            pending.Push((visit.Block, accessed));
            if (children.TryGetValue(visit.Block, out var below))
            {
                foreach (var child in below) pending.Push((child, null));
            }
        }
        if (proven.Count == 0) return body;

        var existing = body.ArrayBoundsProof is { } candidate &&
            candidate.Describes(body.Instructions, body.Locals, body.LocalSignatureTypes)
            ? candidate
            : new ArrayBoundsProof(body.Instructions, body.Locals, body.LocalSignatureTypes, []);
        return body with { ArrayBoundsProof = existing with { InitializedOffsets = existing.InitializedOffsets.Union(proven) } };
    }
}
