// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// A read of the state is the number it holds, and a store of it only changes what later reads are: no code reads the local.
internal sealed class StateAccessRunner(ISlotAccessReader slots, IStateNumberWriter numbers, IStateNumberEraser erased)
    : IStateInstructionRunner
{
    private readonly ISlotAccessReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly IStateNumberWriter _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));
    private readonly IStateNumberEraser _erased = erased ?? throw new ArgumentNullException(nameof(erased));

    public bool? Run(StateWalk walk, CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(walk);
        if (_slots.Read(instruction) is not { Slot: (false, var local), Kind: var kind } || walk.Locals.IndexOf(local) is not (>= 0 and var position))
        {
            return null;
        }
        if (kind == SlotAccessKind.Load)
        {
            if (walk.Values[position] is not { } held) return false;
            _numbers.Write(walk, instruction, held, fromState: true);
            return true;
        }
        var stored = walk.Stack.Pop();
        if (stored.Number is not { } number) return false;
        _erased.Erase(walk, stored);
        walk.Values[position] = number;
        return true;
    }
}
