// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.BoxedLocals;

// A local that only passes a box on, as the result of an inlined method, goes: each of its loads comes right after a store,
// and takes what that one stored. The box is then stored right where it is made.
internal sealed class PassedBoxRewriter(IBoxedStructReader boxes, INonFallthroughEntryFinder entries, ILocalUseReader uses) : IMethodRewriteRule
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
        var passing = _uses.Read(body).Where(pair => !body.PinnedLocals.Contains(pair.Key) && Passes(code, entered, pair.Value)).Select(static pair => pair.Value).ToArray();
        if (passing.Length == 0) return body;
        var rewritten = code.ToArray();
        foreach (var index in passing.SelectMany(static local => local.Loads.Concat(local.Stores)))
        {
            rewritten[index] = code[index] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
        }
        return body with { Instructions = [.. rewritten] };
    }

    // Each store has its load, so the value goes on in every case.
    private bool Passes(ImmutableArray<CilInstruction> code, IReadOnlySet<int> entered, LocalUses uses) =>
        uses.Addresses.IsEmpty &&
        uses.Loads.SequenceEqual(uses.Stores.Select(static store => store + 1)) &&
        !uses.Loads.Any(load => entered.Contains(code[load].Offset)) &&
        uses.Stores.Any(store => _boxes.Read(code[store - 1]) is not null);
}
