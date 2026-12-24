// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IInitializedLoopFinder
{
    // The loop headers whose needed types each have a static field access in a block that strictly dominates the header.
    IReadOnlySet<int> Find(LoopMethod method, IReadOnlyDictionary<int, IReadOnlySet<(EntityKey Type, CliTypeIdentity? Instantiation)>> needs);
}

internal sealed class InitializedLoopFinder(IStaticFieldAccessClassifier accesses, IStaticFieldOwnerReader owners)
    : IInitializedLoopFinder
{
    private readonly IStaticFieldAccessClassifier _accesses = accesses ?? throw new ArgumentNullException(nameof(accesses));
    private readonly IStaticFieldOwnerReader _owners = owners ?? throw new ArgumentNullException(nameof(owners));

    // A loop stays quiet only when each type it needs is initialized before its header: a static field access in a
    // block that strictly dominates the header ran first, initializing the type or throwing before the loop. One walk
    // of the dominator tree counts the accesses on the path to each block. An outer loop needs at least what its inner
    // loops need, and fewer accesses dominate its header than theirs, so it fails whenever one of them does.
    public IReadOnlySet<int> Find(
        LoopMethod method, IReadOnlyDictionary<int, IReadOnlySet<(EntityKey Type, CliTypeIdentity? Instantiation)>> needs)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(needs);
        var initialized = new HashSet<int>();
        if (needs.Count == 0) return initialized;
        var graph = method.Graph;
        var children = new Dictionary<int, List<int>>();
        foreach (var block in graph.ReachableBlocks)
        {
            if (method.Dominators.ImmediateDominator(block) is not { } parent) continue;
            if (!children.TryGetValue(parent, out var list)) children[parent] = list = [];
            list.Add(block);
        }
        var counts = new Dictionary<(EntityKey Type, CliTypeIdentity? Instantiation), int>();
        var pending = new Stack<(int Block, bool Leaving)>();
        pending.Push((graph.Entry.Index, false));
        while (pending.TryPop(out var visit))
        {
            if (visit.Leaving)
            {
                foreach (var owner in Accesses(method, visit.Block)) counts[owner]--;
                continue;
            }
            if (needs.TryGetValue(visit.Block, out var needed) && needed.All(owner => counts.GetValueOrDefault(owner) > 0))
            {
                initialized.Add(visit.Block);
            }
            foreach (var owner in Accesses(method, visit.Block)) counts[owner] = counts.GetValueOrDefault(owner) + 1;
            pending.Push((visit.Block, true));
            foreach (var child in children.GetValueOrDefault(visit.Block) ?? []) pending.Push((child, false));
        }
        return initialized;
    }

    private IEnumerable<(EntityKey Type, CliTypeIdentity? Instantiation)> Accesses(LoopMethod method, int block) =>
        method.Indices(block)
            .Where(index => _accesses.Classify(method.Body.Instructions[index]))
            .Select(index => _owners.Read(method.Body.Instructions[index]).InitializationKey);
}
