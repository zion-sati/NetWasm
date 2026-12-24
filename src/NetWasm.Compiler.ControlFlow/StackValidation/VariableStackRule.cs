// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Loads and stores of arguments and locals.
internal sealed class VariableStackRule(ITypeRepository types, ICoercedValuePopper values) : IInstructionStackRule
{
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly ICoercedValuePopper _values = values ?? throw new ArgumentNullException(nameof(values));

    public ImmutableArray<CilOperation> Operations { get; } =
    [
        CilOperation.LoadArgument, CilOperation.StoreArgument, CilOperation.LoadLocal, CilOperation.StoreLocal,
    ];

    public void Apply(EvaluationStack stack)
    {
        var operation = stack.Instruction.Operation;
        var index = ((CilOperand.Index)stack.Instruction.Operand).Value;
        var kind = operation is CilOperation.LoadArgument or CilOperation.StoreArgument ? Argument(stack, index) : Local(stack, index);
        if (operation is CilOperation.LoadArgument or CilOperation.LoadLocal) stack.Push(kind);
        else _values.Pop(stack, kind);
    }

    private CliValueKind Argument(EvaluationStack stack, int index)
    {
        var method = stack.Body.Method;
        var signature = stack.Body.MethodInstance?.Signature ?? method.Signature;
        if (!method.IsStatic)
        {
            if (index == 0)
            {
                return _types.GetTypeDefinition(method.DeclaringType).IsValueType
                    ? CliValueKind.ManagedAddress
                    : CliValueKind.ManagedReference;
            }
            index--;
        }
        return (uint)index < (uint)signature.ParameterTypes.Length
            ? signature.ParameterTypes[index]
            : throw stack.Invalid($"invalid argument index {index}");
    }

    private static CliValueKind Local(EvaluationStack stack, int index) => (uint)index < (uint)stack.Body.Locals.Length
        ? stack.Body.Locals[index]
        : throw stack.Invalid($"invalid local index {index}");
}
