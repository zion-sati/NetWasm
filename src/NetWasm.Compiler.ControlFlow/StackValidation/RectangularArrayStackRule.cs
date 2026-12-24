// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Arrays of several dimensions, or of one that need not start at zero.
internal sealed class RectangularArrayStackRule(IExpectedValuePopper values) : IInstructionStackRule
{
    private readonly IExpectedValuePopper _values = values ?? throw new ArgumentNullException(nameof(values));

    public ImmutableArray<CilOperation> Operations { get; } =
    [
        CilOperation.NewRectangularArray, CilOperation.NewBoundedRectangularArray,
        CilOperation.LoadRectangularArrayElement, CilOperation.StoreRectangularArrayElement,
        CilOperation.LoadRectangularArrayElementAddress,
    ];

    public void Apply(EvaluationStack stack)
    {
        var type = TypeOperands.RectangularArray(stack.Instruction);
        switch (stack.Instruction.Operation)
        {
            case CilOperation.NewRectangularArray:
                PopIndices(stack, type.ArrayRank);
                stack.Push(CliValueKind.ManagedReference);
                return;
            case CilOperation.NewBoundedRectangularArray:
                // A length and a lower bound for each dimension.
                PopIndices(stack, 2 * type.ArrayRank);
                stack.Push(CliValueKind.ManagedReference);
                return;
            case CilOperation.LoadRectangularArrayElement:
                PopElement(stack, type);
                stack.Push(type.ElementType!.StackKind);
                return;
            case CilOperation.LoadRectangularArrayElementAddress:
                PopElement(stack, type);
                stack.Push(CliValueKind.ManagedAddress);
                return;
            default:
                _values.Pop(stack, type.ElementType!.StackKind);
                PopElement(stack, type);
                return;
        }
    }

    // The indices and the array beneath them.
    private void PopElement(EvaluationStack stack, CliTypeIdentity type)
    {
        PopIndices(stack, type.ArrayRank);
        _values.Pop(stack, CliValueKind.ManagedReference);
    }

    private void PopIndices(EvaluationStack stack, int count)
    {
        for (var index = 0; index < count; index++) _values.Pop(stack, CliValueKind.I4);
    }
}
