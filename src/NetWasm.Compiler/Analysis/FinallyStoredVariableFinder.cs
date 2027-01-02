// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Each handler marks its instructions' range once and one sum over the instructions finds those inside any.
internal sealed class FinallyStoredVariableFinder(ISlotAccessReader slots) : IFinallyStoredVariableFinder
{
    private readonly ISlotAccessReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));

    public IReadOnlySet<(bool IsArgument, int Index)> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var depth = new int[instructions.Length + 1];
        foreach (var region in body.ExceptionRegions.Where(static region => region.Kind == CilExceptionRegionKind.Finally))
        {
            depth[First(instructions, region.HandlerOffset)]++;
            depth[First(instructions, region.HandlerOffset + region.HandlerLength)]--;
        }
        var stored = new HashSet<(bool IsArgument, int Index)>();
        var inside = 0;
        for (var index = 0; index < instructions.Length; index++)
        {
            inside += depth[index];
            if (inside > 0 && _slots.Read(instructions[index]) is { Kind: SlotAccessKind.Store, Slot: var slot }) stored.Add(slot);
        }
        return stored;
    }

    // The index of the first instruction at or past the offset: a handler may end the body.
    private static int First(ImmutableArray<CilInstruction> instructions, int offset)
    {
        var (low, high) = (0, instructions.Length);
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (instructions[middle].Offset < offset) low = middle + 1;
            else high = middle;
        }
        return low;
    }
}
