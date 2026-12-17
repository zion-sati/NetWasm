// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

// Splits struct locals as the replacer it decorates does, with each unbox.any Nullable<T> first built field by field in
// a local of its own so that the local can split too. An expansion only pays where the replacer then splits its local:
// one whose address a call takes (an accessor a level does not inline, a by-reference argument) or whose whole value a
// box, a field, an array element or a call without lanes takes stays whole, in memory as the unbox's value was, so the
// expansion would only be more code, and the unbox stays as it was. So it is for a struct T whose own local stays
// whole, which a copy out of the box then fills in memory. A local the replacer splits needs no memory: it
// splits a local read or written whole only where the struct conventions carry the value in lanes (a return, a call's
// argument or result). As with the replacer's struct arguments, a first try expands every unbox; when only some split,
// a second expands only those, and if any of them then stays whole too, none is expanded.
internal sealed class NullableUnboxSplitter(INullableUnboxExpander expander, IStructLocalScalarReplacer replacer)
    : IStructLocalScalarReplacer
{
    private readonly INullableUnboxExpander _expander = expander ?? throw new ArgumentNullException(nameof(expander));
    private readonly IStructLocalScalarReplacer _replacer = replacer ?? throw new ArgumentNullException(nameof(replacer));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var expanded = _expander.Rewrite(body, static _ => true, out var unboxes);
        if (unboxes.IsEmpty) return _replacer.Rewrite(body);
        var split = _replacer.Rewrite(expanded);
        var kept = Split(split, unboxes);
        if (kept.Count == unboxes.Length) return split;
        if (kept.Count != 0)
        {
            expanded = _expander.Rewrite(body, kept.Contains, out unboxes);
            split = _replacer.Rewrite(expanded);
            if (Split(split, unboxes).Count == unboxes.Length) return split;
        }
        return _replacer.Rewrite(body);
    }

    // The unboxes whose locals the replacer split, which leaves the locals themselves unused.
    private static HashSet<int> Split(CilMethodBody split, ImmutableArray<(int Unbox, int Local, int? Payload)> unboxes)
    {
        var used = split.Instructions
            .Where(static instruction => instruction.Operation is
                CilOperation.LoadLocal or CilOperation.LoadLocalAddress or CilOperation.StoreLocal)
            .Select(static instruction => ((CilOperand.Index)instruction.Operand).Value)
            .ToHashSet();
        return [.. unboxes
            .Where(unbox => !used.Contains(unbox.Local) && (unbox.Payload is not { } payload || !used.Contains(payload)))
            .Select(static unbox => unbox.Unbox)];
    }
}
