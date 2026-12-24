// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

// The values a read of the state can hold, sorted (for the bounds of an ordered test) and hashed (for an equality).
internal sealed record StateSet
{
    private readonly int[] _sorted;
    private readonly HashSet<int> _members;

    public StateSet(IEnumerable<int> states)
    {
        _members = [.. states];
        if (_members.Count == 0) throw new ArgumentException("a state read holds at least one state", nameof(states));
        _sorted = [.. _members];
        Array.Sort(_sorted);
    }

    public int Count => _sorted.Length;

    public int Min => _sorted[0];

    public int Max => _sorted[^1];

    public int this[int position] => _sorted[position];

    public bool Contains(int state) => _members.Contains(state);

    // The position of the first state at least `value`, or Count.
    public int FirstAtLeast(int value)
    {
        var found = Array.BinarySearch(_sorted, value);
        return found >= 0 ? found : ~found;
    }
}
