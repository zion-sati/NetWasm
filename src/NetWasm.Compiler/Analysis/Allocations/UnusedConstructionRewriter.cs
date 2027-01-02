// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations;

// An object that is only popped leaves the arguments of its constructor to be popped, one by one, where they are too many for
// the instructions that are there (UnusedPushRewriter).
internal sealed class UnusedConstructionRewriter(IDroppedPushFinder dropped, INonFallthroughEntryFinder entries) : IMethodRewriteRule
{
    private static readonly CilInstruction Pop = new(0, 1, CilOperation.Pop, new CilOperand.None());

    private readonly IDroppedPushFinder _dropped = dropped ?? throw new ArgumentNullException(nameof(dropped));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        if (!instructions.Any(static instruction => instruction.Operation == CilOperation.NewObject)) return body;

        var entries = _entries.Find(body);
        // The pop that dropped the object drops the first argument.
        var pops = Enumerable.Range(0, instructions.Length)
            .Where(index => instructions[index].Operation == CilOperation.NewObject)
            .Select(index => (Index: index, _dropped.Find(instructions, entries, index)?.Taken))
            .Where(static construction => construction.Taken > 2)
            .ToDictionary(static construction => construction.Index, static construction => construction.Taken!.Value - 1);
        return pops.Count == 0
            ? body
            : RenumberedInstructions.Splice(body, [.. instructions.Select((instruction, index) =>
                pops.TryGetValue(index, out var count) ? Enumerable.Repeat(Pop, count).ToList() : new List<CilInstruction> { instruction })]);
    }
}
