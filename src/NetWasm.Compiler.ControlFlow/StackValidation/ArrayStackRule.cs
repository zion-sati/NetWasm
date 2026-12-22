// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Arrays of one dimension from zero.
internal sealed class ArrayStackRule(IExpectedValuePopper values) : IInstructionStackRule
{
    private readonly IExpectedValuePopper _values = values ?? throw new ArgumentNullException(nameof(values));

    public ImmutableArray<CilOperation> Operations { get; } =
    [
        CilOperation.NewArray, CilOperation.LoadArrayLength, CilOperation.LoadArrayElementReference,
        CilOperation.StoreArrayElementReference, CilOperation.LoadArrayElement, CilOperation.LoadArrayElementAddress,
        CilOperation.StoreArrayElement,
    ];

    public void Apply(EvaluationStack stack)
    {
        switch (stack.Instruction.Operation)
        {
            case CilOperation.NewArray:
                stack.Pop(StackKinds.AddressOffset, "array length must be int32 or native integer");
                stack.Push(CliValueKind.ManagedReference);
                return;
            case CilOperation.LoadArrayLength:
                _values.Pop(stack, CliValueKind.ManagedReference);
                stack.Push(CliValueKind.I4);
                return;
            case CilOperation.LoadArrayElementReference:
                PopElement(stack);
                stack.Push(CliValueKind.ManagedReference);
                return;
            case CilOperation.LoadArrayElement:
                PopElement(stack);
                stack.Push(TypeOperands.Type(stack.Instruction).StackKind);
                return;
            case CilOperation.LoadArrayElementAddress:
                PopElement(stack);
                stack.Push(CliValueKind.ManagedAddress);
                return;
            case CilOperation.StoreArrayElementReference:
                _values.Pop(stack, CliValueKind.ManagedReference);
                PopElement(stack);
                return;
            default:
                _values.Pop(stack, TypeOperands.Type(stack.Instruction).StackKind);
                PopElement(stack);
                return;
        }
    }

    // The index and the array beneath it.
    private void PopElement(EvaluationStack stack)
    {
        stack.Pop(StackKinds.AddressOffset, "array index must be int32 or native integer");
        _values.Pop(stack, CliValueKind.ManagedReference);
    }
}
