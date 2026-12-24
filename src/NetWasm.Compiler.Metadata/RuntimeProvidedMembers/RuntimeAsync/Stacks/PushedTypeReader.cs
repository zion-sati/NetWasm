// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Stacks;

// What the instruction that pushed a value says of it (a local's, an argument's, a field's or a call's type, a constant's, a
// cast's), and a primitive's stack type after arithmetic or a conversion. A field the decoder names by its definition (any
// field of a type that is not generic) takes the type the field's signature gives.
internal sealed class PushedTypeReader : IPushedTypeReader
{
    private static readonly CliTypeIdentity Object = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);

    private readonly IFieldRepository _fields;

    public PushedTypeReader(
        IFieldRepository fields)
    {
        _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    }

    public CliTypeIdentity? Read(MethodInstanceModel method, CilMethodBody body, CilInstruction instruction,
        ImmutableArray<CliTypeIdentity?> popped)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(instruction);
        return (instruction.Operation, instruction.Operand) switch
        {
            (CilOperation.LoadArgument, CilOperand.Index index) => Argument(method, index.Value),
            (CilOperation.LoadArgumentAddress, CilOperand.Index index) => Address(Argument(method, index.Value)),
            (CilOperation.LoadLocal, CilOperand.Index index) => body.LocalSignatureTypes[index.Value],
            (CilOperation.LoadLocalAddress, CilOperand.Index index) => Address(body.LocalSignatureTypes[index.Value]),
            (CilOperation.LoadInt32 or CilOperation.CompareEqual or CilOperation.CompareGreaterThanSigned or
                CilOperation.CompareGreaterThanUnsigned or CilOperation.CompareLessThanSigned or
                CilOperation.CompareLessThanUnsigned or CilOperation.SizeOf or CilOperation.ConvertInt32 or
                CilOperation.ConvertInt32Unsigned, _) => CliTypeIdentity.FromStackKind(CliValueKind.I4),
            (CilOperation.LoadInt64 or CilOperation.ConvertInt64 or CilOperation.ConvertInt64Unsigned, _) =>
                CliTypeIdentity.FromStackKind(CliValueKind.I8),
            (CilOperation.LoadFloat32 or CilOperation.ConvertFloat32, _) => CliTypeIdentity.FromStackKind(CliValueKind.F4),
            (CilOperation.LoadFloat64 or CilOperation.ConvertFloat64 or CilOperation.ConvertFloatUnsigned, _) =>
                CliTypeIdentity.FromStackKind(CliValueKind.F8),
            (CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt or CilOperation.LoadArrayLength or
                CilOperation.LoadFunction or CilOperation.LoadVirtualFunction or CilOperation.LocalAllocate, _) =>
                CliTypeIdentity.FromStackKind(CliValueKind.NativeInt),
            (CilOperation.LoadNull or CilOperation.LoadString or CilOperation.Box or CilOperation.LoadArrayElementReference, _) =>
                Object,
            (CilOperation.LoadField or CilOperation.LoadStaticField, CilOperand.FieldInstance field) => field.Value.FieldType,
            (CilOperation.LoadFieldAddress or CilOperation.LoadStaticFieldAddress, CilOperand.FieldInstance field) =>
                Address(field.Value.FieldType),
            (CilOperation.LoadField or CilOperation.LoadStaticField, CilOperand.Entity field) =>
                    _fields.GetField(field.Key).SignatureType,
            (CilOperation.LoadFieldAddress or CilOperation.LoadStaticFieldAddress, CilOperand.Entity field) =>
                    Address(_fields.GetField(field.Key).SignatureType),
            (CilOperation.ConvertNumeric, CilOperand.NumericConversion conversion) => CliTypeIdentity.FromStackKind(
                conversion.Native ? CliValueKind.NativeInt : conversion.BitWidth == 64 ? CliValueKind.I8 : CliValueKind.I4),
            (CilOperation.Call or CilOperation.CallVirtual, CilOperand.MethodInstance callee) =>
                callee.Value.Signature.ReturnSignatureType,
            (CilOperation.CallIndirect, CilOperand.CallSite site) => site.Signature.ReturnSignatureType,
            (CilOperation.NewObject, CilOperand.MethodInstance constructor) => constructor.Value.DeclaringType,
            (CilOperation.CastClass or CilOperation.UnboxAny or CilOperation.LoadObject or CilOperation.LoadArrayElement,
                CilOperand.TypeIdentity type) => type.Value,
            (CilOperation.IsInstance, CilOperand.TypeIdentity type) => type.Value.IsValueType ? Object : type.Value,
            (CilOperation.Unbox or CilOperation.LoadArrayElementAddress, CilOperand.TypeIdentity type) => Address(type.Value),
            (CilOperation.NewArray, CilOperand.TypeIdentity type) => CliTypeIdentity.SzArray(type.Value),
            (CilOperation.Negate or CilOperation.OnesComplement or CilOperation.CheckFinite or CilOperation.Add or
                CilOperation.Subtract or CilOperation.Multiply or CilOperation.Divide or CilOperation.DivideUnsigned or
                CilOperation.Remainder or CilOperation.RemainderUnsigned or CilOperation.BitwiseAnd or CilOperation.BitwiseOr or
                CilOperation.BitwiseXor or CilOperation.ShiftLeft or CilOperation.ShiftRightSigned or
                CilOperation.ShiftRightUnsigned or CilOperation.AddChecked or CilOperation.AddCheckedUnsigned or
                CilOperation.SubtractChecked or CilOperation.SubtractCheckedUnsigned or CilOperation.MultiplyChecked or
                CilOperation.MultiplyCheckedUnsigned, _) => Primitive(popped[0]),
            _ => null,
        };
    }

    // A primitive's stack type: what arithmetic on it gives.
    private static CliTypeIdentity? Primitive(CliTypeIdentity? operand) =>
        operand is { StackKind: CliValueKind.I4 or CliValueKind.I8 or CliValueKind.F4 or CliValueKind.F8 or CliValueKind.NativeInt } &&
        operand.Shape == CliTypeShape.Primitive
            ? CliTypeIdentity.FromStackKind(operand.StackKind)
            : null;

    private static CliTypeIdentity Argument(MethodInstanceModel method, int index)
    {
        if (method.Definition.IsStatic) return method.Signature.ParameterSignatureTypes[index];
        if (index == 0)
            return method.DeclaringType.IsValueType ? CliTypeIdentity.ManagedByReference(method.DeclaringType) : method.DeclaringType;
        return method.Signature.ParameterSignatureTypes[index - 1];
    }

    private static CliTypeIdentity Address(CliTypeIdentity type) => CliTypeIdentity.ManagedByReference(type);
}
