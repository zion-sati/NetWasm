// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Ranges;

// A slot's value plus or minus a constant. The slot's range must rule out that the sum wraps for any value it can hold: a
// limit on a sum that wrapped says nothing of the slot.
internal sealed class SlotSumReader : ISlotSumReader
{
    public SlotSum? Read(CilOperation operation, ImmutableList<RangeValue>.Builder stack, CliValueKind kind)
    {
        if (operation is not (CilOperation.Add or CilOperation.Subtract) || IntegerRange.Of(kind) is not { } full ||
            stack.Count < 2 || stack[^2] is not { Slot: >= 0 and var slot, Range: { } range } ||
            stack[^1].Range is not { } constant || constant.Low != constant.High)
        {
            return null;
        }
        var added = operation == CilOperation.Add ? constant.Low : -constant.Low;
        return new IntegerRange(range.Low + added, range.High + added).Within(full) ? new(slot, added) : null;
    }
}
