// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.Analysis.LocalValues;

// Each added addition has to be paid for by a store of the local in the same block, so none moves into a loop that only read
// the local. A local that others are read as stays itself, and one that nothing reads gives no other its value.
internal sealed class DerivedLocalFinder(ILocalLoadReader loads, ILocalUseReader uses) : IDerivedLocalFinder
{
    private readonly ILocalLoadReader _loads = loads ?? throw new ArgumentNullException(nameof(loads));
    private readonly ILocalUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));

    public IReadOnlyDictionary<int, DerivedLoad> Find(LocalMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var uses = _uses.Read(method.Body);
        var read = _loads.Read(method, method.Ints.Where(local => uses.TryGetValue(local, out var use) && !use.Loads.IsEmpty).ToHashSet());
        var found = new Dictionary<int, DerivedLoad>();
        var kept = new HashSet<int>();
        var derived = new HashSet<int>();
        // A load no block showed is in code control never reaches.
        foreach (var (local, loads) in read.Loads.Where(pair => pair.Value.Count == uses[pair.Key].Loads.Length)
            .OrderBy(static pair => pair.Value.Count).ThenBy(static pair => pair.Key))
        {
            if (kept.Contains(local)) continue;
            var replaced = loads.Select(load => Replacement(load, derived)).ToArray();
            if (replaced.Any(static load => load is null) || !IsPaid(local, loads, replaced, read.Stores)) continue;
            derived.Add(local);
            for (var index = 0; index < loads.Count; index++)
            {
                var load = replaced[index]!.Value;
                found.Add(loads[index].Offset, load);
                if (load.Source is { } source) kept.Add(source);
            }
        }
        return found;
    }

    // A constant needs no other local; among several locals the one that needs no addition, then the first.
    private static DerivedLoad? Replacement(LocalLoad load, HashSet<int> derived) => load.Held.Class == HeldValue.Constant
        ? new(null, load.Held.Offset)
        : load.Others.Where(other => !derived.Contains(other.Source!.Value)).OrderBy(static other => other.Added != 0).ThenBy(static other => other.Source)
            .Select(static other => (DerivedLoad?)other).FirstOrDefault();

    private static bool IsPaid(
        int local, List<LocalLoad> loads, DerivedLoad?[] replaced, IReadOnlyDictionary<(int Block, int Local), int> stores) =>
        Enumerable.Range(0, loads.Count)
            .Where(index => replaced[index] is { Source: not null, Added: not 0 })
            .GroupBy(index => loads[index].Block)
            .All(added => added.Count() <= stores.GetValueOrDefault((added.Key, local)));
}
