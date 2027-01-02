// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// An object stored to a local and loaded back at once, which then waits on the stack across branches until it is stored to
// another local, is loaded right before that store, as object replacement reads a copy. `Where(...).Select(...)` leaves it
// there while the second delegate is made, if it was not before. The local has no other store, which runs into the load, and
// nobody has its address, so what waits is what it still holds. LocalCopyRewriter does the same within a block, for any load.
internal sealed class StackHeldLoadRewriter(
    INonFallthroughEntryFinder entries,
    IStackValueConsumerFinder consumers,
    ILocalUseReader uses,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IStackValueOriginAnalysis origins) : IMethodRewriteRule
{
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IStackValueConsumerFinder _consumers = consumers ?? throw new ArgumentNullException(nameof(consumers));
    private readonly ILocalUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IStackValueOriginAnalysis _origins = origins ?? throw new ArgumentNullException(nameof(origins));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var entered = _entries.Find(body);
        var waiting = _uses.Read(body)
            .Where(pair => body.Locals[pair.Key] == CliValueKind.ManagedReference && pair.Value is { Stores.Length: 1, Addresses.IsEmpty: true })
            .Select(static pair => (pair.Value.Loads, Load: pair.Value.Stores[0] + 1))
            .Where(local => local.Loads.Contains(local.Load) && _consumers.Find(instructions, entered, local.Load) is null)
            .Select(static local => local.Load)
            .ToArray();
        if (waiting.Length == 0) return body;
        var origins = _origins.Analyze(_stacks.Validate(_graphs.Build(body)));
        List<CilInstruction>[]? replacements = null;
        foreach (var load in waiting)
        {
            // A value that meets another where paths join has no consumers to tell.
            if (origins.ConsumersOf(load) is not { Count: 1 } taken || instructions[taken.Single()].Operation != CilOperation.StoreLocal)
            {
                continue;
            }
            replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
            replacements[load].Clear();
            replacements[taken.Single()].Insert(0, instructions[load]);
        }
        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements);
    }
}
