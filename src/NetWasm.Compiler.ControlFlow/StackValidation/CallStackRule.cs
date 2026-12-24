// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Direct and virtual calls.
internal sealed class CallStackRule(
    ITypeRepository types,
    IMethodTargetReader targets,
    IArgumentPopper arguments,
    IExpectedValuePopper values) : IInstructionStackRule
{
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodTargetReader _targets = targets ?? throw new ArgumentNullException(nameof(targets));
    private readonly IArgumentPopper _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
    private readonly IExpectedValuePopper _values = values ?? throw new ArgumentNullException(nameof(values));

    public ImmutableArray<CilOperation> Operations { get; } =
    [
        CilOperation.Call, CilOperation.CallVirtual,
    ];

    public void Apply(EvaluationStack stack)
    {
        var (target, signature) = _targets.Read(stack.Instruction);
        _arguments.Pop(stack, signature.ParameterTypes);
        if (!target.IsStatic)
        {
            _values.Pop(stack, IsConstrained(stack) || IsValueType(stack.Instruction, target)
                ? CliValueKind.ManagedAddress
                : CliValueKind.ManagedReference);
        }
        else if (stack.Instruction.Operation == CilOperation.CallVirtual)
        {
            throw stack.Invalid("callvirt targets a static method");
        }
        if (signature.ReturnType != CliValueKind.Void)
        {
            stack.Push(signature.ReturnType);
        }
    }

    // An instance call has a receiver on the evaluation stack, so it is not the method's first instruction.
    private static bool IsConstrained(EvaluationStack stack)
    {
        var instructions = stack.Body.Instructions;
        return instructions[CilInstructionIndex.Of(instructions, stack.Instruction) - 1].Operation == CilOperation.Constrained;
    }

    private bool IsValueType(CilInstruction call, MethodDefinitionModel target) => call.Operand is CilOperand.MethodInstance instance
        ? instance.Value.DeclaringType.IsValueType
        : _types.GetTypeDefinition(target.DeclaringType).IsValueType;
}
