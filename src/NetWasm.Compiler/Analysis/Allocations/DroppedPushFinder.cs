// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations;

// Nothing may enter between the push and the pop: the pop would drop another value on that way.
internal sealed class DroppedPushFinder(IDroppedValueClassifier dropped) : IDroppedPushFinder
{
    private readonly IDroppedValueClassifier _dropped = dropped ?? throw new ArgumentNullException(nameof(dropped));

    public DroppedPush? Find(IReadOnlyList<CilInstruction> instructions, IReadOnlySet<int> entries, int index)
    {
        ArgumentNullException.ThrowIfNull(instructions);
        ArgumentNullException.ThrowIfNull(entries);
        return instructions[index].Operation != CilOperation.Nop &&
            Next(instructions, entries, index) is { } next && instructions[next].Operation == CilOperation.Pop &&
            _dropped.Classify(instructions[index]) is { } taken
                ? new(next, taken)
                : null;
    }

    private static int? Next(IReadOnlyList<CilInstruction> instructions, IReadOnlySet<int> entries, int index)
    {
        for (var next = index + 1; next < instructions.Count; next++)
        {
            if (entries.Contains(instructions[next].Offset))
            {
                return null;
            }
            if (instructions[next].Operation != CilOperation.Nop)
            {
                return next;
            }
        }
        return null;
    }
}
