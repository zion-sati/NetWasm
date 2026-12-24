// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

internal sealed class DeclaredArrayTypeReader(IFieldRepository fields) : IDeclaredArrayTypeReader
{
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public CliTypeIdentity? Read(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.LoadStaticField or CilOperation.LoadField, Operand: CilOperand.FieldInstance { Value: var field } } =>
            field.FieldType,
        { Operation: CilOperation.LoadStaticField or CilOperation.LoadField, Operand: CilOperand.Entity { Key: var field } } =>
            _fields.GetField(field).SignatureType,
        { Operation: CilOperation.NewArray, Operand: CilOperand.TypeIdentity { Value: var element } } =>
            CliTypeIdentity.SzArray(element),
        _ => null,
    };
}
