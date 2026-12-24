// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal sealed class CounterUpdateParser : ICounterUpdateParser
{
    public (int Load, int Store, int Step)? Parse(ByRefLoop loop, int counter, int store, CilOperation operation)
    {
        var instructions = loop.Body.Instructions;
        var sequence = new InstructionSequence(instructions);
        if (instructions[store] is not { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var stored } } ||
            stored != counter)
        {
            return null;
        }
        var op = sequence.Previous(store, loop.Head);
        var constant = sequence.Previous(op, loop.Head);
        if (constant >= loop.Head && instructions[constant].Operation == CilOperation.ConvertNativeInt &&
            loop.Body.Locals[counter] == CliValueKind.NativeInt)
        {
            constant = sequence.Previous(constant, loop.Head);
        }
        var load = sequence.Previous(constant, loop.Head);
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
}
