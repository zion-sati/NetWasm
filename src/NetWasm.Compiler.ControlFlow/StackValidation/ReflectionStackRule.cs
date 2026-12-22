// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Member tokens, and the reflection objects made of tokens and objects.
internal sealed class ReflectionStackRule(IExpectedValuePopper values) : IInstructionStackRule
{
    private readonly IExpectedValuePopper _values = values ?? throw new ArgumentNullException(nameof(values));

    public ImmutableArray<CilOperation> Operations { get; } =
    [
        CilOperation.LoadFieldToken, CilOperation.LoadMethodToken, CilOperation.MaterializeType,
        CilOperation.MaterializeMethod, CilOperation.MaterializeField, CilOperation.GetObjectType,
    ];

    public void Apply(EvaluationStack stack)
    {
        var operand = stack.Instruction.Operand;
        switch (stack.Instruction.Operation)
        {
            case CilOperation.LoadFieldToken:
                if (operand is not CilOperand.FieldInstance) throw stack.Invalid("field token has no field operand");
                stack.Push(CliValueKind.NativeInt);
                return;
            case CilOperation.LoadMethodToken:
                if (operand is not CilOperand.MethodInstance) throw stack.Invalid("method token has no method operand");
                stack.Push(CliValueKind.NativeInt);
                return;
            case CilOperation.MaterializeType:
                _values.Pop(stack, CliValueKind.I4);
                break;
            case CilOperation.GetObjectType:
                _values.Pop(stack, operand is CilOperand.TypeIdentity ? CliValueKind.ManagedAddress : CliValueKind.ManagedReference);
                break;
            default:
                PopMemberHandles(stack);
                break;
        }
        stack.Push(CliValueKind.ManagedReference);
    }

    // A member's handle, beneath its declaring type's where the instruction takes two.
    private void PopMemberHandles(EvaluationStack stack)
    {
        if (stack.Instruction.Operand is not CilOperand.Index { Value: var count })
        {
            throw stack.Invalid("member materialization has no arity operand");
        }
        if (count is not (1 or 2)) throw stack.Invalid("member materialization arity is invalid");
        if (count == 2) _values.Pop(stack, CliValueKind.I4);
        _values.Pop(stack, CliValueKind.NativeInt);
    }
}
