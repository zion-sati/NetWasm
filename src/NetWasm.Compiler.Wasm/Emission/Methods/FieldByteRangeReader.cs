// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal interface IFieldByteRangeReader
{
    // The bytes an instance field access names within its struct, or null for a static field.
    (int Offset, int Size)? Read(CilInstruction instruction);
}

// The byte range an ldfld, stfld or ldflda names, which may name a static field too (the object is then evaluated and
// dropped). The decoder names a field by instance or by token. StructLaneFieldResolver reads the same place with the
// field's type for the lanes: one question, to be answered once.
internal sealed class FieldByteRangeReader(IFieldRepository fields, IInstanceFieldLayoutProvider layouts) : IFieldByteRangeReader
{
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IInstanceFieldLayoutProvider _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));

    public (int Offset, int Size)? Read(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return instruction.Operand is CilOperand.FieldInstance field
            ? field.Value.Definition.IsStatic ? null : Range(_layouts.GetFieldLayout(field.Value))
            : Read(((CilOperand.Entity)instruction.Operand).Key);
    }

    private (int Offset, int Size)? Read(EntityKey key) =>
        _fields.GetField(key).IsStatic ? null : Range(_layouts.GetFieldLayout(key));

    private static (int Offset, int Size) Range(FieldLayout layout) => (layout.Offset, layout.Size);
}
