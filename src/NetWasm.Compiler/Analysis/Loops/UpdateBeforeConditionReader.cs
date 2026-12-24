// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// The update just before the condition: `i = i + c`, a counter that rises, or `i = i - c`, one that a for loop counts down.
internal sealed class UpdateBeforeConditionReader(ICounterUpdateParser updates, CilOperation operation) : ICounterUpdateReader
{
    private readonly ICounterUpdateParser _updates = updates ?? throw new ArgumentNullException(nameof(updates));

    public (int Load, int Store, int Step)? Read(ByRefLoop loop, int counter)
    {
        var sequence = new InstructionSequence(loop.Body.Instructions);
        var store = sequence.Previous(loop.Condition, loop.Head);
        return store >= loop.Head && _updates.Parse(loop, counter, store, operation) is { } update && update.Load >= loop.Head
            ? update
            : null;
    }
}
