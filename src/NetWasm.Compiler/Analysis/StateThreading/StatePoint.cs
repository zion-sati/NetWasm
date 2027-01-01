// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Analysis.StateThreading;

// A block entered with one state: what each state local holds, null for one that is unknown or that nothing reads before
// it is stored again, and the state's values on the stack, bottom first, null for every other value. A known value on the
// stack is only known, not pushed: nothing but tests of the state take it, and those are decided. Two ways into a block
// that agree on all of it enter the same point, unless the point is a copy, by its number, made so that a loop is entered at one block.
internal sealed record StatePoint(int Block, ImmutableArray<int?> Values, ImmutableArray<int?> Stack, int Copy = 0)
{
    public bool Equals(StatePoint? other) =>
        other is not null && Block == other.Block && Copy == other.Copy && Values.SequenceEqual(other.Values) && Stack.SequenceEqual(other.Stack);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Block);
        hash.Add(Copy);
        foreach (var value in Values) hash.Add(value);
        foreach (var value in Stack) hash.Add(value);
        return hash.ToHashCode();
    }
}
