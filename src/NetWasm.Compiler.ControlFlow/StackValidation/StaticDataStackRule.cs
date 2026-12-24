// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Constant data the assembly holds: arrays filled from it, spans over it and reads of it.
internal sealed class StaticDataStackRule(IExpectedValuePopper values) : IInstructionStackRule
{
    private readonly IExpectedValuePopper _values = values ?? throw new ArgumentNullException(nameof(values));

    public ImmutableArray<CilOperation> Operations { get; } =
    [
        CilOperation.InitializeArrayData, CilOperation.CreateReadOnlySpanFromRva, CilOperation.LoadStaticDataElement,
    ];

    public void Apply(EvaluationStack stack)
    {
        var operand = stack.Instruction.Operand;
        switch (stack.Instruction.Operation)
        {
            case CilOperation.InitializeArrayData:
                if (operand is not CilOperand.ArrayInitializerData { Value.IsDefaultOrEmpty: false })
                {
                    throw stack.Invalid("array initializer data is empty");
                }
                _values.Pop(stack, CliValueKind.ManagedReference);
                return;
            case CilOperation.CreateReadOnlySpanFromRva:
                if (operand is not CilOperand.ReadOnlySpanData) throw stack.Invalid("RVA span creation metadata is missing");
                stack.Push(CliValueKind.ValueType);
                return;
            default:
                var data = operand as CilOperand.ReadOnlySpanData ?? throw stack.Invalid("static data element metadata is missing");
                _values.Pop(stack, CliValueKind.I4);
                stack.Push(data.ElementType.StackKind);
                return;
        }
    }
}
