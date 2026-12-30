// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays;

// The array whose length the guard reads, or the one whose length went into the local the guard compares with, on every way
// to the guard. An array the method only takes as an argument is in no local, and bounds none.
internal sealed class LoopBoundArrayFinder(IHeldSlotsReader slots, IArrayLengthLocalFinder lengths) : ILoopBoundArrayFinder
{
    private readonly IHeldSlotsReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly IArrayLengthLocalFinder _lengths = lengths ?? throw new ArgumentNullException(nameof(lengths));

    public ImmutableArray<int> Find(ValidatedControlFlowGraph controlFlow, ImmutableArray<ArrayLoopInduction> loops, DominatorTree dominators)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentNullException.ThrowIfNull(dominators);
        if (loops.All(static loop => loop.LengthLocal < 0)) return [.. loops.Select(static loop => loop.ArrayLocal)];
        var slots = _slots.Read(controlFlow);
        var lengths = _lengths.Find(controlFlow, slots, dominators);
        return
        [
            .. loops.Select(loop => lengths.TryGetValue(loop.LengthLocal, out var length) && !length.Array.IsArgument &&
                dominators[loop.GuardBlock].Contains(slots.Blocks[length.LengthRead])
                    ? length.Array.Index
                    : loop.ArrayLocal),
        ];
    }
}
