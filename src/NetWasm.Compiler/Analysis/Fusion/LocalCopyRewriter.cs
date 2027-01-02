// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// A local loaded, left on the stack under other work and then stored to another local is loaded right before that store, as
// object replacement reads a copy. `x = Source(); x.State = 1; return x;` leaves the object there while its field is set.
// Nothing between the two may store to the local, and nothing in the body may take its address.
internal sealed class LocalCopyRewriter(
    INonFallthroughEntryFinder entries,
    IStackValueConsumerFinder consumers,
    ILocalUseReader uses) : IMethodRewriteRule
{
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IStackValueConsumerFinder _consumers = consumers ?? throw new ArgumentNullException(nameof(consumers));
    private readonly ILocalUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var entered = _entries.Find(body);
        List<CilInstruction>[]? replacements = null;
        foreach (var local in _uses.Read(body).Values.Where(static local => local.Addresses.IsEmpty))
        {
            foreach (var load in local.Loads)
            {
                if (_consumers.Find(instructions, entered, load) is not { } store || store == load + 1 ||
                    instructions[store].Operation != CilOperation.StoreLocal ||
                    local.Stores.Any(other => load < other && other < store))
                {
                    continue;
                }
                replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
                replacements[load].Clear();
                replacements[store].Insert(0, instructions[load]);
            }
        }
        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements);
    }
}
