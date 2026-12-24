// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IUnchangedTailArgumentFinder
{
    // Which of the tail call's arguments (the call at index call, passing count arguments) is the parameter of the same
    // position, loaded since the last branch target before the call and not stored since. The caller gives a reachable
    // call in a body with no protected regions, so only the instruction before reaches each instruction in that run, a
    // conditional branch's fallthrough included: an unconditional branch, a return or a throw in it would leave the call
    // unreachable. The run's pushes and pops are replayed once, from the stack it starts with; an instruction of unknown
    // effect (an indirect call, or a call nothing resolves) leaves every argument changed.
    bool[] Find(ImmutableArray<CilInstruction> instructions, StackDictionary entryStacks, IReadOnlySet<int> targets, int call, int count);
}

internal sealed class UnchangedTailArgumentFinder(IStackEffectResolver effects) : IUnchangedTailArgumentFinder
{
    private readonly IStackEffectResolver _effects = effects ?? throw new ArgumentNullException(nameof(effects));

    public bool[] Find(ImmutableArray<CilInstruction> instructions, StackDictionary entryStacks, IReadOnlySet<int> targets, int call,
        int count)
    {
        ArgumentNullException.ThrowIfNull(entryStacks);
        ArgumentNullException.ThrowIfNull(targets);
        var unchanged = new bool[count];
        var start = call;
        while (start > 0 && !targets.Contains(instructions[start].Offset))
        {
            start--;
        }
        // The instruction that pushed each value on the stack, or -1 for a value it did not push alone.
        var pushed = Enumerable.Repeat(-1, entryStacks[instructions[start].Offset].Length).ToList();
        var lastStore = new Dictionary<int, int>();
        for (var index = start; index < call; index++)
        {
            if (_effects.Resolve(instructions[index]) is not var (pops, pushes)) return unchanged;
            pushed.RemoveRange(pushed.Count - pops, pops);
            for (var value = 0; value < pushes; value++) pushed.Add(pushes == 1 ? index : -1);
            if (instructions[index] is { Operation: CilOperation.StoreArgument, Operand: CilOperand.Index stored })
            {
                lastStore[stored.Value] = index;
            }
        }
        for (var argument = 0; argument < count; argument++)
        {
            if (pushed[pushed.Count - count + argument] is not (>= 0 and var producer)) continue;
            unchanged[argument] = instructions[producer] is { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index loaded } &&
                loaded.Value == argument && lastStore.GetValueOrDefault(argument, -1) < producer;
        }
        return unchanged;
    }
}
