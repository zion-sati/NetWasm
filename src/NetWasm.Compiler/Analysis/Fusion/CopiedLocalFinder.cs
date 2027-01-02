// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// One walk over the body. A copy counts until either local is stored again or control can come from elsewhere, and only
// between locals of one type, since a store to a smaller integer cuts the value.
// A pinned local doesn't only pass on its object: it keeps the object while a pointer into it is used, which no load shows.
internal sealed class CopiedLocalFinder(INonFallthroughEntryFinder entries, ILocalUseReader uses) : ICopiedLocalFinder
{
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly ILocalUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));

    public CopiedLocals? Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var used = _uses.Read(body);
        var entered = _entries.Find(body);
        // How often each local was stored so far: a copy holds while neither count changes.
        var stores = new int[body.Locals.Length];
        var copies = new Dictionary<int, LocalCopy>();
        var loads = new Dictionary<int, int>();
        var copied = new Dictionary<int, List<int>>();
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var instruction = body.Instructions[index];
            if (entered.Contains(instruction.Offset)) copies.Clear();
            if (Local(instruction, CilOperation.LoadLocal) is { } loaded)
            {
                if (copies.TryGetValue(loaded, out var copy) && copy.Stores == stores[loaded] && copy.SourceStores == stores[copy.Source])
                {
                    loads[index] = copy.Source;
                }
            }
            else if (Local(instruction, CilOperation.StoreLocal) is { } stored)
            {
                stores[stored]++;
                if (index == 0 || entered.Contains(instruction.Offset) ||
                    Local(body.Instructions[index - 1], CilOperation.LoadLocal) is not { } origin)
                {
                    continue;
                }
                var source = loads.GetValueOrDefault(index - 1, origin);
                if (source == stored || body.PinnedLocals.Contains(stored) ||
                    !used[source].Addresses.IsEmpty || !used[stored].Addresses.IsEmpty ||
                    body.LocalSignatureTypes[source] != body.LocalSignatureTypes[stored])
                {
                    continue;
                }
                copies[stored] = new(source, stores[source], stores[stored]);
                if (!copied.TryGetValue(stored, out var places)) copied[stored] = places = [];
                places.Add(index);
            }
        }
        var passed = copied.Where(pair => used[pair.Key].Loads.All(loads.ContainsKey)).ToArray();
        return passed.Length == 0
            ? null
            : new(passed.SelectMany(pair => used[pair.Key].Loads).ToDictionary(static load => load, load => loads[load]),
                [.. passed.SelectMany(static pair => pair.Value)]);
    }

    private static int? Local(CilInstruction instruction, CilOperation operation) =>
        instruction.Operation == operation && instruction.Operand is CilOperand.Index { Value: var local } ? local : null;

    // Which local a copy came from, and how often each of the two had been stored when it was made.
    private readonly record struct LocalCopy(int Source, int SourceStores, int Stores);
}
