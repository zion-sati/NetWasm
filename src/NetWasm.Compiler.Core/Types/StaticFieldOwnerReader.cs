// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Core.Types;

// A field instance names its declaring type and that type's instantiation; a field definition, met before a generic
// context is known, names only its declaring type.
public sealed class StaticFieldOwnerReader(IFieldRepository fields) : IStaticFieldOwnerReader
{
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public StaticFieldOwner Read(CilInstruction access)
    {
        ArgumentNullException.ThrowIfNull(access);
        return access.Operand switch
        {
            CilOperand.FieldInstance field => new(field.Value.Definition.DeclaringType, field.Value.DeclaringType),
            CilOperand.Entity entity => new(_fields.GetField(entity.Key).DeclaringType, null),
            _ => throw new ArgumentException("The instruction does not access a static field.", nameof(access)),
        };
    }
}
