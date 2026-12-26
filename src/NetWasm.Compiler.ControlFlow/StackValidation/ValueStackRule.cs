// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Instructions that copy, drop, choose or make values without reading memory.
internal sealed class ValueStackRule : IInstructionStackRule
{
    public ImmutableArray<CilOperation> Operations { get; } =
    [
        CilOperation.Duplicate, CilOperation.Pop, CilOperation.Select, CilOperation.ShuffleConstant,
        CilOperation.ShufflePairConstant, CilOperation.DefaultValue,
    ];

    public void Apply(EvaluationStack stack)
    {
        switch (stack.Instruction.Operation)
        {
            case CilOperation.Duplicate:
                stack.Push(stack.Peek());
                return;
            case CilOperation.Pop:
                stack.Pop();
                return;
            case CilOperation.Select:
                stack.Push(PopSelected(stack));
                return;
            case CilOperation.ShuffleConstant:
                stack.Push(stack.Pop(StackKinds.V128, "a constant shuffle takes a vector"));
                return;
            case CilOperation.ShufflePairConstant:
                stack.Pop(StackKinds.V128, "a constant shuffle of a pair takes two vectors");
                stack.Push(stack.Pop(StackKinds.V128, "a constant shuffle of a pair takes two vectors"));
                return;
            default:
                stack.Push(TypeOperands.Type(stack.Instruction).StackKind);
                return;
        }
    }

    // An int32 condition beneath it, two numbers of one kind: the result has that kind.
    private static CliValueKind PopSelected(EvaluationStack stack)
    {
        const string NotNumeric = "operation requires a numeric operand";
        var condition = stack.Pop();
        var whenFalse = stack.Pop(StackKinds.Numeric, NotNumeric);
        var whenTrue = stack.Pop(StackKinds.Numeric, NotNumeric);
        return condition == CliValueKind.I4 && whenTrue == whenFalse
            ? whenTrue
            : throw stack.Invalid(
                $"select takes two numbers of one kind and an int32 condition: {whenTrue}, {whenFalse}, {condition}");
    }
}
