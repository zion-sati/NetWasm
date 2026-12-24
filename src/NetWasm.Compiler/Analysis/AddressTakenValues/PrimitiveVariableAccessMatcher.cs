// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

// A primitive's or enum's local or argument: an indirect access or initobj of a type as wide as the variable's, or of
// its primitive's or enum's value field, loads or stores its value. A store of a narrow value through the address
// truncates it, which the folded store does too. initobj stores the variable's zero; a native integer's stays a store
// through its address.
internal sealed class PrimitiveVariableAccessMatcher : IAddressedVariableAccessMatcher
{
    public ImmutableArray<CliValueKind> Kinds { get; } =
        [CliValueKind.I4, CliValueKind.I8, CliValueKind.F4, CliValueKind.F8, CliValueKind.NativeInt];

    public WholeVariableAccess? Match(CilInstruction access, CliTypeIdentity variable)
    {
        ArgumentNullException.ThrowIfNull(access);
        ArgumentNullException.ThrowIfNull(variable);
        if (PrimitiveStorageWidths.Of(variable) is not { } width ||
            !(access.Operand switch
            {
                CilOperand.TypeIdentity { Value: var type } =>
                    Matches(PrimitiveStorageWidths.Of(type), width, access.Operation),
                CilOperand.FieldInstance { Value: var field } =>
                    field.DeclaringType.Equals(variable) &&
                    Matches(PrimitiveStorageWidths.Of(field.FieldType), width, access.Operation),
                _ => false,
            }))
        {
            return null;
        }
        if (access.Operation != CilOperation.InitializeObject)
        {
            return WholeVariableAccess.Value;
        }
        return Zero(width) is { } zero ? new WholeVariableAccess(zero) : null;
    }

    // A load or initobj reads or clears as its type's own width and signedness. A store writes its type's bytes
    // whatever their signedness: CIL has no stind.u1 or stind.u2, so a byte's, bool's or char's store through an
    // address names i1 or i2, and its folded store converts to the variable's own type.
    private static bool Matches(string? access, string width, CilOperation operation) =>
        access == width ||
        operation is CilOperation.StoreObject or CilOperation.StoreField && access is not null && Bytes(access) == Bytes(width);

    private static string Bytes(string width) => width switch
    {
        "u1" or "i1" => "1",
        "u2" or "i2" => "2",
        _ => width,
    };

    private static (CilOperation Operation, CilOperand Operand)? Zero(string width) => width switch
    {
        "i4" or "u1" or "i1" or "u2" or "i2" => (CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
        "i8" => (CilOperation.LoadInt64, new CilOperand.ConstantI8(0)),
        "f4" => (CilOperation.LoadFloat32, new CilOperand.ConstantF4(0)),
        "f8" => (CilOperation.LoadFloat64, new CilOperand.ConstantF8(0)),
        _ => null,
    };
}
