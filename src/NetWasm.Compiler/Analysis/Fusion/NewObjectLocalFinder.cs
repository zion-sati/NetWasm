// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// A store right after a newobj, or after a load of another such local. A class goes from a local to its copies, each once,
// and a local that is also stored anything else, or another class, is out, with its copies.
internal sealed class NewObjectLocalFinder(
    INonFallthroughEntryFinder entries,
    ILocalUseReader uses,
    IReplaceableConstructionReader constructions) : INewObjectLocalFinder
{
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly ILocalUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IReplaceableConstructionReader _constructions = constructions ?? throw new ArgumentNullException(nameof(constructions));

    public IReadOnlyDictionary<int, CliTypeIdentity> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var classes = new Dictionary<int, CliTypeIdentity>();
        var sources = new List<(int Copy, int Source)>();
        var other = new HashSet<int>();
        IReadOnlySet<int>? entered = null;
        foreach (var (local, use) in _uses.Read(body))
        {
            if (!use.Addresses.IsEmpty) other.Add(local);
            foreach (var store in use.Stores)
            {
                if (store == 0 || (entered ??= _entries.Find(body)).Contains(instructions[store].Offset)) other.Add(local);
                else if (instructions[store - 1] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var source } }) sources.Add((local, source));
                else if (_constructions.Read(instructions[store - 1]) is not { Type: var made } || classes.TryGetValue(local, out var known) && known != made) other.Add(local);
                else classes[local] = made;
            }
        }

        if (classes.Count == 0) return classes;
        var copies = sources.ToLookup(static copy => copy.Source, static copy => copy.Copy);
        var given = new Queue<int>(classes.Keys);
        while (given.TryDequeue(out var source))
        {
            foreach (var copy in copies[source])
            {
                if (classes.TryAdd(copy, classes[source])) given.Enqueue(copy);
                else if (classes[copy] != classes[source]) other.Add(copy);
            }
        }

        // A copy of a local no new object reaches holds something else.
        other.UnionWith(sources.Where(copy => !classes.ContainsKey(copy.Source)).Select(static copy => copy.Copy));
        var dropped = new Queue<int>(other);
        while (dropped.TryDequeue(out var source))
        {
            classes.Remove(source);
            foreach (var copy in copies[source].Where(other.Add)) dropped.Enqueue(copy);
        }

        return classes;
    }
}
