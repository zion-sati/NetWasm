// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;

// Facts about one body, by instruction index: where its stack values come from, the block of each instruction, where each
// local and argument is stored, in order, and those whose address the method takes.
internal sealed record HeldSlots(
    ImmutableArray<CilInstruction> Instructions,
    StackValueOrigins Origins,
    ImmutableArray<int> Blocks,
    IReadOnlyDictionary<Slot, ImmutableArray<int>> Stores,
    IReadOnlySet<Slot> Exposed)
{
    // The instruction that pushed the value the consumer takes, counted from the top of its stack.
    public int? Producer(int consumer, int fromTop) =>
        Origins.Producer(consumer, Origins.Producers[consumer].Length - 1 - fromTop);
}
