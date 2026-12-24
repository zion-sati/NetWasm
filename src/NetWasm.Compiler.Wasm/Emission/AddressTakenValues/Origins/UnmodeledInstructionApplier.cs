// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;

internal sealed class UnmodeledInstructionApplier(IProducedValueCounter producedValues) : IUnmodeledInstructionApplier
{
    private readonly IProducedValueCounter _producedValues = producedValues ?? throw new ArgumentNullException(nameof(producedValues));

    public void Apply<TOrigin>(StructuredMethod method, ImmutableArray<CilInstruction> instructions, int index,
        List<ImmutableHashSet<TOrigin>> origins, Action<ImmutableHashSet<TOrigin>> escape)
    {
        var last = index + 1 >= instructions.Length;
        if (origins.All(static origin => origin.IsEmpty))
        {
            origins.Clear();
            if (!last)
            {
                origins.AddRange(Enumerable.Repeat(ImmutableHashSet<TOrigin>.Empty,
                    method.InstructionEntryStacks[instructions[index + 1].Offset].Length));
            }
            return;
        }

        if (last)
        {
            foreach (var origin in origins) escape(origin);
            origins.Clear();
            return;
        }

        var outgoingCount = method.InstructionEntryStacks[instructions[index + 1].Offset].Length;
        var producedCount = _producedValues.Count(instructions[index]);
        var consumedCount = origins.Count + producedCount - outgoingCount;
        if (consumedCount < 0 || consumedCount > origins.Count)
        {
            foreach (var origin in origins) escape(origin);
            origins.Clear();
            origins.AddRange(Enumerable.Repeat(ImmutableHashSet<TOrigin>.Empty, outgoingCount));
            return;
        }

        foreach (var origin in origins.Skip(origins.Count - consumedCount)) escape(origin);
        origins.RemoveRange(origins.Count - consumedCount, consumedCount);
        origins.AddRange(Enumerable.Repeat(ImmutableHashSet<TOrigin>.Empty, producedCount));
    }
}
