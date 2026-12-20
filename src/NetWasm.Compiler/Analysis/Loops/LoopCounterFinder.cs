// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// A loop's counter: Local, a local of int or native int the loop writes once, as `Local = Local + Step`; Load starts
// that update and Store ends it.
internal sealed record LoopCounter(int Local, int Load, int Store, int Step);

internal interface ILoopCounterFinder
{
    // The counters of the loop from head up to its backward branch at back, in the order of their updates.
    ImmutableArray<LoopCounter> Find(
        CilMethodBody body, MethodBranchLayout layout, int head, int back,
        IReadOnlySet<(bool Argument, int Index)> addressed);
}

// Locals of int or native int, whose address nothing takes, that the loop writes once, as `i = i + c` or `i - c`
// with a constant c (widened for a native int), which no branch enters after the counter's load.
internal sealed class LoopCounterFinder : ILoopCounterFinder
{
    public ImmutableArray<LoopCounter> Find(
        CilMethodBody body, MethodBranchLayout layout, int head, int back,
        IReadOnlySet<(bool Argument, int Index)> addressed)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(addressed);
        var instructions = body.Instructions;
        var counters = ImmutableArray.CreateBuilder<LoopCounter>();
        var writes = Enumerable.Range(head, back - head)
            .Where(index => instructions[index].Operation == CilOperation.StoreLocal)
            .GroupBy(index => ((CilOperand.Index)instructions[index].Operand).Value);
        foreach (var write in writes)
        {
            var local = write.Key;
            if (write.Count() != 1 || addressed.Contains((false, local)) ||
                body.Locals[local] is not (CliValueKind.I4 or CliValueKind.NativeInt))
            {
                continue;
            }
            var store = write.Single();
            var operation = Previous(instructions, store, head);
            var constant = Previous(instructions, operation, head);
            if (constant >= head && instructions[constant].Operation is CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt &&
                body.Locals[local] == CliValueKind.NativeInt)
            {
                constant = Previous(instructions, constant, head);
            }
            var load = Previous(instructions, constant, head);
            if (load >= head &&
                instructions[operation].Operation is CilOperation.Add or CilOperation.Subtract &&
                instructions[constant] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var step } } &&
                step is > int.MinValue and not 0 &&
                instructions[load] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var read } } &&
                read == local &&
                !Enumerable.Range(load + 1, store - load).Any(next => layout.Sources.ContainsKey(next)))
            {
                counters.Add(new(local, load, store, instructions[operation].Operation == CilOperation.Add ? step : -step));
            }
        }
        return counters.ToImmutable();
    }

    // The instruction before index, past any nops, or one before first when there is none.
    private static int Previous(ImmutableArray<CilInstruction> instructions, int index, int first)
    {
        do index--;
        while (index >= first && instructions[index].Operation == CilOperation.Nop);
        return index;
    }
}
