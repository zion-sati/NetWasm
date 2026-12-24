// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Quotients;

internal sealed class QuotientCandidateReader : IQuotientCandidateReader
{
    public QuotientCandidates Read(ValidatedControlFlowGraph controlFlow)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        var body = controlFlow.Graph.MethodBody;
        var instructions = body.Instructions;
        var starts = controlFlow.Graph.Blocks.Select(static block => block.StartOffset).ToHashSet();
        var excluded = Excluded(body);
        var divisions = new Dictionary<int, QuotientDivision>();
        var remainders = new Dictionary<int, QuotientKey>();
        for (var index = 2; index < instructions.Length; index++)
        {
            var instruction = instructions[index];
            var unsigned = instruction.Operation is CilOperation.DivideUnsigned or CilOperation.RemainderUnsigned;
            if (instruction.Operation is not (CilOperation.Divide or CilOperation.DivideUnsigned or
                    CilOperation.Remainder or CilOperation.RemainderUnsigned) ||
                starts.Contains(instruction.Offset) || starts.Contains(instructions[index - 1].Offset) ||
                OperandOf(instructions[index - 2]) is not { } dividend || OperandOf(instructions[index - 1]) is not { } divisor ||
                excluded.Contains(dividend) || excluded.Contains(divisor) ||
                !controlFlow.InstructionEntryStacks.TryGetValue(instruction.Offset, out var stack) ||
                stack[^1] != stack[^2] || stack[^1] is not (CliValueKind.I4 or CliValueKind.I8 or CliValueKind.NativeInt))
            {
                continue;
            }
            var key = new QuotientKey(dividend, divisor, unsigned);
            if (instruction.Operation is CilOperation.Divide or CilOperation.DivideUnsigned) divisions[index] = new(key, stack[^1]);
            else remainders[index] = key;
        }
        return new(divisions, remainders);
    }

    private static QuotientOperand? OperandOf(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.LoadLocal or CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var slot } } =>
            new QuotientOperand(instruction.Operation, slot),
        { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var value } } =>
            new QuotientOperand(CilOperation.LoadInt32, value),
        { Operation: CilOperation.LoadInt64, Operand: CilOperand.ConstantI8 { Value: var value } } =>
            new QuotientOperand(CilOperation.LoadInt64, value),
        _ => null,
    };

    // The slot loads no quotient may hold: slots whose address the method takes and slots a handler or filter stores.
    private static HashSet<QuotientOperand> Excluded(CilMethodBody body)
    {
        var excluded = new HashSet<QuotientOperand>();
        foreach (var instruction in body.Instructions)
        {
            var load = instruction.Operation switch
            {
                CilOperation.LoadLocalAddress => CilOperation.LoadLocal,
                CilOperation.LoadArgumentAddress => CilOperation.LoadArgument,
                CilOperation.StoreLocal when InHandler(body, instruction.Offset) => CilOperation.LoadLocal,
                CilOperation.StoreArgument when InHandler(body, instruction.Offset) => CilOperation.LoadArgument,
                _ => (CilOperation?)null,
            };
            if (load is { } operation) excluded.Add(new(operation, ((CilOperand.Index)instruction.Operand).Value));
        }
        return excluded;
    }

    private static bool InHandler(CilMethodBody body, int offset) => body.ExceptionRegions.Any(region =>
        offset >= region.HandlerOffset && offset < region.HandlerOffset + region.HandlerLength ||
        region.FilterOffset is { } filter && offset >= filter && offset < region.HandlerOffset);
}
