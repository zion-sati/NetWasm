// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// A field access names its field by instantiation, or by definition when neither it nor its class is generic.
internal sealed class AccessedFieldReader(IFieldRepository fields) : IAccessedFieldReader
{
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public AccessedField Read(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        if (instruction.Operand is CilOperand.FieldInstance { Value: var field })
        {
            return new(field.Definition.Key, field.FieldType, field.Definition.DeclaringType);
        }
        var key = CilOperands.FieldKey(instruction.Operand);
        var definition = _fields.GetField(key);
        return new(key, definition.SignatureType, definition.DeclaringType);
    }
}
