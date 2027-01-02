// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExactArrayStores;

// A value has the type of the local, argument, field, element or result it comes from, or the one a cast, a newobj or a
// newarr names. A field is read by its type whether the decoder resolved its instance or left its key; a call whose method
// it left the key of says nothing, nor does a type parameter. A newarr's array is exact, and so is any whose type the element prover accepts.
public sealed class PushedSlotReader(IFieldRepository fields, IExactElementTypeProver elements) : IPushedSlotReader
{
    private static readonly CliTypeIdentity String =
        CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IExactElementTypeProver _elements = elements ?? throw new ArgumentNullException(nameof(elements));

    public StackSlot Read(
        CilInstruction instruction,
        IReadOnlyList<StackSlot> before,
        ImmutableArray<CliTypeIdentity> localSignatureTypes,
        Func<int, CliTypeIdentity> argumentType,
        Dictionary<CliTypeIdentity, bool> soleElements)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(argumentType);
        ArgumentNullException.ThrowIfNull(soleElements);
        return instruction.Operation switch
        {
            CilOperation.LoadNull => StackSlot.Null,
            CilOperation.NewArray => instruction.Operand is CilOperand.TypeIdentity { Value: var element }
                ? new(CliTypeIdentity.SzArray(element), IsExactArray: true)
                : default,
            _ => Type(instruction, before, localSignatureTypes, argumentType) is { IsValueType: false, ContainsGenericParameters: false } type
                ? new(type, _elements.Prove(type, soleElements))
                : default,
        };
    }

    private CliTypeIdentity? Type(
        CilInstruction instruction,
        IReadOnlyList<StackSlot> before,
        ImmutableArray<CliTypeIdentity> localSignatureTypes,
        Func<int, CliTypeIdentity> argumentType) => (instruction.Operation, instruction.Operand) switch
        {
            (CilOperation.LoadString, _) => String,
            (CilOperation.LoadLocal, CilOperand.Index local) => localSignatureTypes[local.Value],
            (CilOperation.LoadArgument, CilOperand.Index argument) => argumentType(argument.Value),
            (CilOperation.LoadField or CilOperation.LoadStaticField, CilOperand.FieldInstance field) => field.Value.FieldType,
            (CilOperation.LoadField or CilOperation.LoadStaticField, CilOperand.Entity field) => _fields.GetField(field.Key).SignatureType,
            (CilOperation.LoadField or CilOperation.LoadStaticField, _) =>
                throw new InvalidOperationException($"The field load at {instruction.Offset} has no field operand."),
            (CilOperation.Call or CilOperation.CallVirtual, CilOperand.MethodInstance method) => method.Value.Signature.ReturnSignatureType,
            (CilOperation.NewObject, CilOperand.MethodInstance constructor) => constructor.Value.DeclaringType,
            (CilOperation.CastClass or CilOperation.IsInstance or CilOperation.UnboxAny or CilOperation.LoadArrayElement or
                CilOperation.LoadObject, CilOperand.TypeIdentity named) => named.Value,
            (CilOperation.LoadArrayElementReference, _) when before.Count >= 2 => before[^2].Type?.ElementType,
            _ => null,
        };
}
