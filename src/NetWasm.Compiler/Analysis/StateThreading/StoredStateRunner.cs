// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// The accesses of a state local whose stores stay. Any instruction that can throw leads to the handler that uses one, so each
// store stays where it is. A load is the number stored last, or stays too where a handler may have stored another, and after
// a store that counts: a path for each number it counts to would be a copy of the loop for each time it runs.
internal sealed class StoredStateRunner(ISlotAccessReader slots, IStateNumberWriter numbers) : IStateInstructionRunner
{
    private readonly ISlotAccessReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly IStateNumberWriter _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));

    public bool? Run(StateWalk walk, CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(walk);
        if (_slots.Read(instruction) is not { Slot: (false, var local), Kind: var kind } || !walk.Stored.Contains(local)) return null;
        var position = walk.Locals.IndexOf(local);
        if (kind == SlotAccessKind.Load)
        {
            if (walk.Values[position] is { } held)
            {
                _numbers.Write(walk, instruction, held, fromState: true);
                return true;
            }
            walk.Stack.Push(new(Number: null, FromState: false, Pushed: null));
        }
        else
        {
            var stored = walk.Stack.Pop();
            if (stored.OnlyKnown) return false;
            walk.Values[position] = walk.Counting.Contains(instruction.Offset) ? null : stored.Number;
        }
        walk.Kept.Add(instruction);
        return true;
    }
}
