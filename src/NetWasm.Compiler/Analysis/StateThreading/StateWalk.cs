// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// A block's run from a point so far: what the state locals and the stack hold, the instructions kept, and where it goes.
internal sealed class StateWalk(ImmutableArray<int> locals, StatePoint start)
{
    public ImmutableArray<int> Locals { get; } = locals;

    // Those of the locals whose stores stay, and the offsets of the stores that count.
    public ImmutableHashSet<int> Stored { get; init; } = [];

    public ImmutableHashSet<int> Counting { get; init; } = [];

    // What each of the locals holds.
    public int?[] Values { get; } = [.. start.Values];

    public Stack<StateValue> Stack { get; } =
        new(start.Stack.Select(static number => new StateValue(number, number is not null, Pushed: null)));

    // An instruction erased leaves a null, so the positions of the others stand.
    public List<CilInstruction?> Kept { get; } = [];

    // Where the last instruction kept branches to, and where the block goes on to.
    public int? Taken { get; set; }

    public int? Next { get; set; }

    // Whether the state decided a branch.
    public bool Decided { get; set; }
}
