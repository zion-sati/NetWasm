// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.FreshObjects;

// The values pushed since the evaluation stack was last known, over any number of values that are not: null is a value
// nothing is known of, and so is every pop past the known ones.
internal sealed class FreshStack
{
    internal static FreshStack Empty { get; } = new([], 0);

    private readonly ImmutableStack<FreshValue?> _values;

    private FreshStack(ImmutableStack<FreshValue?> values, int depth)
    {
        _values = values;
        Depth = depth;
    }

    internal int Depth { get; }

    // From the top.
    internal IEnumerable<FreshValue?> Values => _values;

    internal FreshStack Push(FreshValue? value) => new(_values.Push(value), Depth + 1);

    internal FreshStack Pop(out FreshValue? value)
    {
        if (Depth == 0)
        {
            value = null;
            return this;
        }
        return new(_values.Pop(out value), Depth - 1);
    }

    // The top values, each as the function gives it; this stack when it changes none and all are kept.
    internal FreshStack Top(int depth, Func<int, FreshValue?, FreshValue?> replace)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(depth, Depth);
        var kept = new FreshValue?[depth];
        var changed = depth != Depth;
        var place = 0;
        foreach (var value in _values)
        {
            if (place == depth) break;
            kept[place] = replace(place, value);
            changed |= kept[place] != value;
            place++;
        }
        if (!changed) return this;
        var values = ImmutableStack<FreshValue?>.Empty;
        for (var index = depth - 1; index >= 0; index--) values = values.Push(kept[index]);
        return new(values, depth);
    }
}
