// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Boxing, unboxing and casts.
internal sealed class ObjectStackRule(IExpectedValuePopper values) : IInstructionStackRule
{
    private readonly IExpectedValuePopper _values = values ?? throw new ArgumentNullException(nameof(values));

    public ImmutableArray<CilOperation> Operations { get; } =
    [
        CilOperation.Box, CilOperation.Unbox, CilOperation.UnboxAny, CilOperation.CastClass, CilOperation.IsInstance,
    ];

    public void Apply(EvaluationStack stack)
    {
        var operation = stack.Instruction.Operation;
        _values.Pop(stack, operation == CilOperation.Box
            ? TypeOperands.Type(stack.Instruction).StackKind
            : CliValueKind.ManagedReference);
        stack.Push(operation switch
        {
            CilOperation.Unbox => CliValueKind.ManagedAddress,
            CilOperation.UnboxAny => TypeOperands.Type(stack.Instruction).StackKind,
            _ => CliValueKind.ManagedReference,
        });
    }
}
