// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.GenericCycles;

internal sealed class NamedParameterReader(ICalleeMethodBodyReader bodies) : INamedParameterReader
{
    private readonly ICalleeMethodBodyReader _bodies =
        bodies ?? throw new ArgumentNullException(nameof(bodies));

    // Which of a method's type parameters (its declaring type's, then its own) the code of its definition names in the
    // methods, fields and types its instructions use; null when the definition has no IL of its own (an intrinsic or a
    // body the compiler provides for each instance, which a definition alone cannot build) or its body cannot be read. A
    // callee's signature is in the callee's own parameters, so only its declaring type and method arguments are this
    // method's.
    public ImmutableArray<bool>? Read(MethodInstanceModel method)
    {
        if (method.Definition.IsIntrinsic || !method.Definition.HasManagedBody ||
            !_bodies.TryReadMethodBody(method.Definition, out var body))
        {
            return null;
        }
        var declaring = method.DeclaringType.TypeArguments.Length;
        var named = new bool[declaring + method.MethodArguments.Length];
        foreach (var instruction in body.Instructions)
        {
            switch (instruction.Operand)
            {
                case CilOperand.MethodInstance { Value: var callee }:
                    Mark(callee.DeclaringType);
                    foreach (var argument in callee.MethodArguments)
                    {
                        Mark(argument);
                    }
                    break;
                case CilOperand.FieldInstance { Value: var field }:
                    Mark(field.DeclaringType);
                    break;
                case CilOperand.TypeIdentity { Value: var type }:
                    Mark(type);
                    break;
                case CilOperand.ExactType { Value: var type }:
                    Mark(type);
                    break;
            }
        }
        return [.. named];

        void Mark(CliTypeIdentity type)
        {
            var position = type.Shape switch
            {
                CliTypeShape.GenericTypeParameter => type.GenericParameterIndex,
                CliTypeShape.GenericMethodParameter => declaring + type.GenericParameterIndex,
                _ => -1,
            };
            if ((uint)position < (uint)named.Length)
            {
                named[position] = true;
            }
            foreach (var child in type.Components)
            {
                Mark(child);
            }
        }
    }
}
