// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

internal sealed class ManagedCallReader(IMethodRepository methods) : IManagedCallReader
{
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public ManagedCall Read(
        CilInstruction instruction,
        IReadOnlyList<ImmutableHashSet<int>> stack)
    {
        MethodDefinitionModel definition;
        MethodSignatureModel signature;
        string? identity;
        if (instruction.Operand is CilOperand.MethodInstance instance)
        {
            definition = instance.Value.Definition;
            signature = instance.Value.Signature;
            identity = instance.Value.CanonicalName;
        }
        else
        {
            definition = _methods.GetMethod(
                ((CilOperand.Entity)instruction.Operand).Key);
            signature = definition.Signature;
            identity = null;
        }

        var isNewObject = instruction.Operation == CilOperation.NewObject;
        var hasReceiver = !definition.IsStatic && !isNewObject;
        var consumed = signature.ArgumentCount(hasReceiver);
        var first = stack.Count - consumed;
        var arguments = ImmutableDictionary.CreateBuilder<int, ImmutableHashSet<int>>();
        if (hasReceiver)
        {
            arguments.Add(0, stack[first]);
        }
        var parameterOffset = definition.FirstParameterArgument;
        for (var index = 0; index < signature.ParameterTypes.Length; index++)
        {
            arguments.Add(index + parameterOffset,
                stack[first + index + (hasReceiver ? 1 : 0)]);
        }
        return new(definition, identity, arguments.ToImmutable());
    }
}
