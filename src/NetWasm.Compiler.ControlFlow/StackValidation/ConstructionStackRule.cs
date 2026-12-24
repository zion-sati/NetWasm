// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// The construction of an object or a value.
internal sealed class ConstructionStackRule(
    ITypeRepository types,
    IMethodTargetReader targets,
    IArgumentPopper arguments) : IInstructionStackRule
{
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodTargetReader _targets = targets ?? throw new ArgumentNullException(nameof(targets));
    private readonly IArgumentPopper _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));

    public ImmutableArray<CilOperation> Operations { get; } =
    [
        CilOperation.NewObject,
    ];

    public void Apply(EvaluationStack stack)
    {
        var (constructor, signature) = _targets.Read(stack.Instruction);
        if (constructor.IsStatic || constructor.Name != ".ctor")
        {
            throw stack.Invalid("newobj does not target an instance constructor");
        }
        _arguments.Pop(stack, signature.ParameterTypes);
        stack.Push(stack.Instruction.Operand is CilOperand.MethodInstance instance
            ? instance.Value.DeclaringType.StackKind
            : Identity(_types.GetTypeDefinition(constructor.DeclaringType)).StackKind);
    }

    private static CliTypeIdentity Identity(TypeDefinitionModel type) =>
        CliTypeIdentity.Named(type.Key.Assembly, type.Namespace, type.Name, type.IsValueType);
}
