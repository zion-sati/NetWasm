// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Loads and stores of fields, and an instance field's address.
internal sealed class FieldStackRule(IFieldRepository fields, ICoercedValuePopper values) : IInstructionStackRule
{
    private const StackKinds Receivers = StackKinds.ManagedReference | StackKinds.ManagedAddress | StackKinds.NativeInt |
        StackKinds.ValueType | StackKinds.V128;

    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ICoercedValuePopper _values = values ?? throw new ArgumentNullException(nameof(values));

    public ImmutableArray<CilOperation> Operations { get; } =
    [
        CilOperation.LoadField, CilOperation.LoadFieldAddress, CilOperation.StoreField, CilOperation.LoadStaticField,
        CilOperation.StoreStaticField,
    ];

    public void Apply(EvaluationStack stack)
    {
        switch (stack.Instruction.Operation)
        {
            case CilOperation.LoadField:
                var kind = Kind(stack.Instruction);
                PopReceiver(stack);
                stack.Push(kind);
                return;
            case CilOperation.LoadFieldAddress:
                PopReceiver(stack);
                stack.Push(CliValueKind.ManagedAddress);
                return;
            case CilOperation.StoreField:
                _values.Pop(stack, Kind(stack.Instruction));
                PopReceiver(stack);
                return;
            case CilOperation.LoadStaticField:
                stack.Push(Kind(stack.Instruction));
                return;
            default:
                _values.Pop(stack, Kind(stack.Instruction));
                return;
        }
    }

    private CliValueKind Kind(CilInstruction instruction) => instruction.Operand switch
    {
        CilOperand.Entity entity => _fields.GetField(entity.Key).FieldType,
        CilOperand.FieldInstance instance => instance.Value.FieldType.StackKind,
        _ => throw new InvalidOperationException("field instruction has no field operand"),
    };

    private static void PopReceiver(EvaluationStack stack)
    {
        var receiver = stack.Pop();
        if (!Receivers.Holds(receiver)) throw stack.Invalid($"expected managed receiver but found {receiver}");
    }
}
