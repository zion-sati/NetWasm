// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// A counted loop's one update of its counter, which no branch enters part way through: `i = i + c` just before the
// condition (a counter that rises), `i = i - c` just before it (one that counts down), or `i = i - c` as the body's
// first statement (one that falls, as upstream's searches count down what is left), with c > 0 (a native int counter's constant widened). Load is the update's first
// instruction and Store its store.
internal static class CounterUpdates
{
    public static (int Load, int Store, int Step)? Rising(ByRefLoop loop, int counter)
    {
        var instructions = loop.Body.Instructions;
        var store = Previous(instructions, loop.Condition, loop.Head);
        return store >= loop.Head && Parsed(loop, counter, store, CilOperation.Add) is { } update && update.Load >= loop.Head
            ? update
            : null;
    }

    // `i = i - c` just before the condition, as a for loop that counts down compiles.
    public static (int Load, int Store, int Step)? FallingBeforeCondition(ByRefLoop loop, int counter)
    {
        var instructions = loop.Body.Instructions;
        var store = Previous(instructions, loop.Condition, loop.Head);
        return store >= loop.Head && Parsed(loop, counter, store, CilOperation.Subtract) is { } update && update.Load >= loop.Head
            ? update
            : null;
    }

    public static (int Load, int Store, int Step)? Falling(ByRefLoop loop, int counter)
    {
        var instructions = loop.Body.Instructions;
        var load = Next(instructions, loop.Head - 1, loop.Condition);
        var constant = Next(instructions, load, loop.Condition);
        var operation = Next(instructions, constant, loop.Condition);
        if (operation < loop.Condition && instructions[operation].Operation == CilOperation.ConvertNativeInt)
        {
            operation = Next(instructions, operation, loop.Condition);
        }
        var store = Next(instructions, operation, loop.Condition);
        return store < loop.Condition && Parsed(loop, counter, store, CilOperation.Subtract) is { } update && update.Load == load
            ? update
            : null;
    }

    // `ldloc counter; ldc.i4 c [conv.i]; op; stloc counter` ending at store, with nothing branching into it after its load.
    private static (int Load, int Store, int Step)? Parsed(ByRefLoop loop, int counter, int store, CilOperation operation)
    {
        var instructions = loop.Body.Instructions;
        if (instructions[store] is not { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var stored } } ||
            stored != counter)
        {
            return null;
        }
        var op = Previous(instructions, store, loop.Head);
        var constant = Previous(instructions, op, loop.Head);
        if (constant >= loop.Head && instructions[constant].Operation == CilOperation.ConvertNativeInt &&
            loop.Body.Locals[counter] == CliValueKind.NativeInt)
        {
            constant = Previous(instructions, constant, loop.Head);
        }
        var load = Previous(instructions, constant, loop.Head);
        if (load < loop.Head || instructions[op].Operation != operation ||
            instructions[constant] is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: > 0 and var step } } ||
            instructions[load] is not { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var read } } ||
            read != counter)
        {
            return null;
        }
        for (var index = load + 1; index <= store; index++)
        {
            if (loop.Targets.Contains(instructions[index].Offset)) return null;
        }
        return (load, store, step);
    }

    // The instruction before index, past any nops, or one before first when there is none.
    private static int Previous(ImmutableArray<CilInstruction> instructions, int index, int first)
    {
        do index--;
        while (index >= first && instructions[index].Operation == CilOperation.Nop);
        return index;
    }

    // The instruction after index, past any nops, or last when there is none before it.
    private static int Next(ImmutableArray<CilInstruction> instructions, int index, int last)
    {
        do index++;
        while (index < last && instructions[index].Operation == CilOperation.Nop);
        return index;
    }
}
