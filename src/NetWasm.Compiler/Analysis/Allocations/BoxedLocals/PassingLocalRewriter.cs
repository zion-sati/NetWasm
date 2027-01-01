// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.BoxedLocals;

// A local whose one store is copied to a second local right after it goes: `stloc x; ldloc x; stloc y`. Any other load of it takes the
// second one, and comes in the straight code after the copy, before the second is stored again.
internal sealed class PassingLocalRewriter(INonFallthroughEntryFinder entries, ILocalUseReader uses) : IMethodRewriteRule
{
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly ILocalUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        while (Shortened(body) is { } shortened) body = shortened;
        return body;
    }

    // Of a row of copies every other one goes, so a row of any length takes few rounds.
    private CilMethodBody? Shortened(CilMethodBody body)
    {
        var code = body.Instructions;
        var entered = _entries.Find(body);
        var uses = _uses.Read(body);
        var changed = new HashSet<int>();
        List<CilInstruction>[]? replacements = null;
        int[]? ends = null;
        foreach (var (local, use) in uses.OrderBy(static pair => pair.Key))
        {
            if (!Holds(local) || use.Stores.Length != 1 || !Follows(use.Stores[0] + 1) || !Follows(use.Stores[0] + 2)) continue;
            var store = use.Stores[0];
            if (code[store + 1] is not { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var loaded } } || loaded != local ||
                code[store + 2] is not { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var next } } || !Holds(next)) continue;
            var stored = uses[next].Stores;
            var again = stored.BinarySearch(store + 2) + 1;
            var end = (ends ??= StraightEnds())[store + 3];
            if (again < stored.Length) end = Math.Min(end, stored[again]);
            if (use.Loads.Any(load => load <= store || load >= end) || changed.Contains(local) || changed.Contains(next)) continue;
            changed.UnionWith([local, next]);
            replacements ??= [.. code.Select(static instruction => new List<CilInstruction> { instruction })];
            foreach (var load in use.Loads) replacements[load] = [code[load] with { Operand = code[store + 2].Operand }];
            (replacements[store], replacements[store + 1], replacements[store + 2]) = ([code[store + 2]], [], []);
        }

        return replacements is null ? null : RenumberedInstructions.Splice(body, replacements);

        // The instruction runs only after the one before it.
        bool Follows(int index) => index < code.Length && !entered.Contains(code[index].Offset);

        // For each instruction, the first one from it on that something else enters, or the end of the body.
        int[] StraightEnds()
        {
            var found = new int[code.Length + 1];
            found[code.Length] = code.Length;
            for (var index = code.Length - 1; index >= 0; index--) found[index] = Follows(index) ? found[index + 1] : index;
            return found;
        }

        bool Holds(int local) => body.Locals[local] == CliValueKind.ManagedReference && uses[local].Addresses.IsEmpty && !body.PinnedLocals.Contains(local);
    }
}
