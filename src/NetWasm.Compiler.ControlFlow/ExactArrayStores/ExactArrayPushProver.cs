// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExactArrayStores;

// newarr, and a load of a local, an argument or a field typed as an array of exact elements. A field is read by its type
// whether the decoder resolved its instance or left its key.
public sealed class ExactArrayPushProver(IFieldRepository fields, IExactElementTypeProver elements) : IExactArrayPushProver
{
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IExactElementTypeProver _elements = elements ?? throw new ArgumentNullException(nameof(elements));

    public bool Prove(
        CilInstruction instruction,
        ImmutableArray<CliTypeIdentity> localSignatureTypes,
        Func<int, CliTypeIdentity> argumentType,
        Dictionary<CliTypeIdentity, bool> sealedClasses)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(argumentType);
        ArgumentNullException.ThrowIfNull(sealedClasses);
        return instruction.Operation switch
        {
            CilOperation.NewArray => true,
            CilOperation.LoadLocal => _elements.Prove(localSignatureTypes[Index(instruction)], sealedClasses),
            CilOperation.LoadArgument => _elements.Prove(argumentType(Index(instruction)), sealedClasses),
            CilOperation.LoadField or CilOperation.LoadStaticField => instruction.Operand switch
            {
                CilOperand.FieldInstance field => _elements.Prove(field.Value.FieldType, sealedClasses),
                CilOperand.Entity field => _elements.Prove(_fields.GetField(field.Key).SignatureType, sealedClasses),
                _ => throw new InvalidOperationException($"The field load at {instruction.Offset} has no field operand."),
            },
            _ => false,
        };
    }

    private static int Index(CilInstruction instruction) => ((CilOperand.Index)instruction.Operand).Value;
}
