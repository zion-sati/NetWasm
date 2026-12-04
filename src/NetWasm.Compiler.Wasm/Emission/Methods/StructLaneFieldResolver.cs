// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal interface IStructLaneFieldResolver
{
    // The offset and type of the instance field an ldfld, ldflda or stfld names; null for any other instruction.
    (int Offset, CliTypeIdentity Type)? Resolve(CilInstruction instruction);
}

// A field access's place in its struct, which picks the lane a struct kept in lanes holds it in. The decoder names a
// field of a non-generic type by its definition (an Entity operand) and one of a generic instantiation, or whose stack
// kind differs from its definition's, by its instance, so both resolve: a struct the scalar replacer leaves whole gets
// lanes whichever way its fields are named.
internal sealed class StructLaneFieldResolver(IFieldRepository fields, IInstanceFieldLayoutProvider layouts) : IStructLaneFieldResolver
{
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IInstanceFieldLayoutProvider _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));

    public (int Offset, CliTypeIdentity Type)? Resolve(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        if (instruction.Operation is not (CilOperation.LoadField or CilOperation.LoadFieldAddress or CilOperation.StoreField))
        {
            return null;
        }
        return instruction.Operand switch
        {
            CilOperand.FieldInstance field when !field.Value.Definition.IsStatic =>
                (_layouts.GetFieldLayout(field.Value).Offset, field.Value.FieldType),
            CilOperand.Entity entity when _fields.GetField(entity.Key) is { IsStatic: false } definition =>
                (_layouts.GetFieldLayout(entity.Key).Offset, definition.SignatureType),
            _ => null,
        };
    }
}
