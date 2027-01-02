// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.BoxedLocals;

// A box stored to one local and copied to a second right after that is in the first alone: neither has another store, so
// both always hold the same. An iterator that goes on with its enumerator in a second loop leaves one local for each.
internal sealed class CopiedBoxRewriter(IBoxedStructReader boxes, INonFallthroughEntryFinder entries, ILocalUseReader uses) : IMethodRewriteRule
{
    private readonly IBoxedStructReader _boxes = boxes ?? throw new ArgumentNullException(nameof(boxes));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly ILocalUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var code = body.Instructions;
        if (!code.Any(instruction => _boxes.Read(instruction) is not null)) return body;
        var entered = _entries.Find(body);
        var held = _uses.Read(body).Where(pair => pair.Value is { Stores.Length: 1, Addresses.IsEmpty: true } && !body.PinnedLocals.Contains(pair.Key))
            .ToDictionary(static pair => pair.Value.Stores[0], static pair => (Local: pair.Key, pair.Value.Loads));
        var rewritten = code.ToArray();
        var changed = false;
        foreach (var (store, first) in held.Where(pair => _boxes.Read(code[pair.Key - 1]) is not null && !entered.Contains(code[pair.Key].Offset)))
        {
            // Each copy is made right after the one before it.
            for (var last = store; Follows(last) is var load && first.Loads.Contains(load) && held.TryGetValue(Follows(load), out var copy); last = Follows(load))
            {
                rewritten[load] = Nop(code[load]);
                rewritten[Follows(load)] = Nop(code[Follows(load)]);
                foreach (var use in copy.Loads) rewritten[use] = code[use] with { Operand = new CilOperand.Index(first.Local) };
                changed = true;
            }
        }
        return changed ? body with { Instructions = [.. rewritten] } : body;

        // The instruction that runs only after this one, past what does nothing, or none. Something ends the method.
        int Follows(int index)
        {
            do
            {
                index++;
                if (entered.Contains(code[index].Offset)) return -1;
            }
            while (code[index].Operation == CilOperation.Nop);
            return index;
        }
    }

    private static CilInstruction Nop(CilInstruction instruction) => instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
}
