// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Arrays;

// What a method's accesses have proven while the repeated array access planner walks it: the plan's three sets; the
// references, element pairs, dimensions and rows the current block has checked; and, for the slots that hold one
// value for the whole method, the accesses the dominance pass decides and the blocks that accessed each.
internal sealed class ArrayAccessFacts(HashSet<Slot> exposed, HashSet<Slot> stable)
{
    // Slots exposed by address, which can change without a store instruction.
    public HashSet<Slot> Exposed { get; } = exposed ?? throw new ArgumentNullException(nameof(exposed));

    // Slots that hold one value for the whole method.
    public HashSet<Slot> Stable { get; } = stable ?? throw new ArgumentNullException(nameof(stable));

    public ImmutableHashSet<int>.Builder CheckedAccesses { get; } = ImmutableHashSet.CreateBuilder<int>();
    public ImmutableHashSet<int>.Builder NonNull { get; } = ImmutableHashSet.CreateBuilder<int>();
    public ImmutableHashSet<(int Offset, int Dimension)>.Builder Dimensions { get; } =
        ImmutableHashSet.CreateBuilder<(int Offset, int Dimension)>();

    public HashSet<Slot> CheckedReferences { get; } = [];
    public HashSet<(Slot Array, ArrayAccessOrigin Index)> CheckedPairs { get; } = [];
    public HashSet<(Slot Array, int Dimension, ArrayAccessOrigin Index)> CheckedDimensions { get; } = [];
    public HashSet<ArrayRow> CheckedRows { get; } = [];
    public HashSet<(ArrayRow Row, ArrayAccessOrigin Index)> CheckedRowPairs { get; } = [];

    public List<(int Block, int Offset, Slot Array)> Unproven { get; } = [];
    public Dictionary<Slot, HashSet<int>> AccessedBlocks { get; } = [];
    public List<(int Block, int Offset, Slot Array, ArrayAccessOrigin Index)> UnprovenPairs { get; } = [];
    public Dictionary<(Slot Array, ArrayAccessOrigin Index), HashSet<int>> PairBlocks { get; } = [];

    // A block starts with nothing checked.
    internal void StartBlock()
    {
        CheckedReferences.Clear();
        CheckedPairs.Clear();
        CheckedDimensions.Clear();
        CheckedRows.Clear();
        CheckedRowPairs.Clear();
    }

    // A store to the slot forgets what the block checked through it.
    internal void Forget(Slot stored)
    {
        CheckedReferences.Remove(stored);
        CheckedPairs.RemoveWhere(pair => pair.Array == stored || Nullable.Equals(pair.Index.Slot, stored));
        CheckedDimensions.RemoveWhere(entry => entry.Array == stored || Nullable.Equals(entry.Index.Slot, stored));
        CheckedRows.RemoveWhere(row => row.Mentions(stored));
        CheckedRowPairs.RemoveWhere(pair => pair.Row.Mentions(stored) || Nullable.Equals(pair.Index.Slot, stored));
    }

    internal void ForgetRows()
    {
        CheckedRows.Clear();
        CheckedRowPairs.Clear();
    }

    // An access whose reference this block already checked skips its null check; one of a stable slot may yet be
    // dominated by another block's.
    internal void Dereference(Slot slot, int offset, int block)
    {
        if (CheckedReferences.Contains(slot))
        {
            NonNull.Add(offset);
        }
        else if (Stable.Contains(slot))
        {
            Unproven.Add((block, offset, slot));
        }
        if (Stable.Contains(slot))
        {
            if (!AccessedBlocks.TryGetValue(slot, out var blocks)) AccessedBlocks[slot] = blocks = [];
            blocks.Add(block);
        }
    }

    internal RepeatedArrayAccessPlan ToPlan() =>
        new(CheckedAccesses.ToImmutable(), NonNull.ToImmutable()) { CheckedDimensions = Dimensions.ToImmutable() };
}
