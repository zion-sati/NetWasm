// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IFieldDeclaringTypeReader
{
    // The definition of the type that declares the field; null for an operand that names no field.
    TypeDefinitionModel? Read(CilOperand operand);
}

internal sealed class FieldDeclaringTypeReader(ITypeRepository types, IFieldRepository fields) : IFieldDeclaringTypeReader
{
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public TypeDefinitionModel? Read(CilOperand operand) => operand switch
    {
        CilOperand.FieldInstance { Value.Definition.DeclaringType: var declaring } => _types.GetTypeDefinition(declaring),
        CilOperand.Entity { Key: var key } => _types.GetTypeDefinition(_fields.GetField(key).DeclaringType),
        _ => null,
    };
}
