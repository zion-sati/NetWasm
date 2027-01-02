// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Reads, writes and allocations of memory at an address.
internal sealed class MemoryStackRule(IExpectedValuePopper values, ICoercedValuePopper stored) : IInstructionStackRule
{
    private readonly IExpectedValuePopper _values = values ?? throw new ArgumentNullException(nameof(values));
    private readonly ICoercedValuePopper _stored = stored ?? throw new ArgumentNullException(nameof(stored));

    public ImmutableArray<CilOperation> Operations { get; } =
    [
        CilOperation.LoadObject, CilOperation.StoreObject, CilOperation.CopyObject, CilOperation.InitializeObject,
        CilOperation.LocalAllocate, CilOperation.CopyBlock, CilOperation.InitializeBlock, CilOperation.CompareExchange,
    ];

    public void Apply(EvaluationStack stack)
    {
        switch (stack.Instruction.Operation)
        {
            case CilOperation.LoadObject:
                PopAddress(stack);
                stack.Push(TypeOperands.Type(stack.Instruction).StackKind);
                return;
            case CilOperation.StoreObject:
                _stored.Pop(stack, TypeOperands.Type(stack.Instruction).StackKind);
                PopAddress(stack);
                return;
            case CilOperation.CopyObject:
                PopAddress(stack);
                PopAddress(stack);
                return;
            case CilOperation.InitializeObject:
                PopAddress(stack);
                return;
            case CilOperation.LocalAllocate:
                stack.Pop(StackKinds.AddressOffset, "localloc requires an int32 or native-integer size");
                stack.Push(CliValueKind.NativeInt);
                return;
            case CilOperation.CopyBlock:
                PopBlockSize(stack);
                PopAddress(stack);
                PopAddress(stack);
                return;
            case CilOperation.InitializeBlock:
                PopBlockSize(stack);
                _values.Pop(stack, CliValueKind.I4);
                PopAddress(stack);
                return;
            default:
                var kind = TypeOperands.Type(stack.Instruction).StackKind;
                _values.Pop(stack, kind);
                _values.Pop(stack, kind);
                _values.Pop(stack, CliValueKind.ManagedAddress);
                stack.Push(kind);
                return;
        }
    }

    private static void PopAddress(EvaluationStack stack) =>
        stack.Pop(StackKinds.ManagedAddress | StackKinds.NativeInt, "operation requires an address operand");

    private static void PopBlockSize(EvaluationStack stack) =>
        stack.Pop(StackKinds.AddressOffset, "block size must be int32 or native integer");
}
