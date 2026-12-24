// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// The place of an instance field in its struct: its first byte, its size, and its type.
internal readonly record struct InstanceFieldPlace(int Offset, int Size, CliTypeIdentity Type);

internal interface IInstanceFieldPlaceReader
{
    // The place of the instance field an ldfld, ldflda or stfld names; null for a static field or any other instruction.
    InstanceFieldPlace? Read(CilInstruction instruction);
}

// The decoder names a field of a non-generic type by its definition (an Entity operand) and one of a generic
// instantiation, or whose stack kind differs from its definition's, by its instance, so both are read: the instance's
// field type, the definition's signature type. An ldfld, ldflda or stfld may name a static field too (the object is then
// evaluated and dropped), which has no place in a struct.
internal sealed class InstanceFieldPlaceReader(IFieldRepository fields, IInstanceFieldLayoutProvider layouts)
    : IInstanceFieldPlaceReader
{
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IInstanceFieldLayoutProvider _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));

    public InstanceFieldPlace? Read(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        if (instruction.Operation is not (CilOperation.LoadField or CilOperation.LoadFieldAddress or CilOperation.StoreField))
        {
            return null;
        }
        return instruction.Operand switch
        {
            CilOperand.FieldInstance field => field.Value.Definition.IsStatic
                ? null
                : Place(_layouts.GetFieldLayout(field.Value), field.Value.FieldType),
            CilOperand.Entity entity => _fields.GetField(entity.Key) is { IsStatic: false } definition
                ? Place(_layouts.GetFieldLayout(entity.Key), definition.SignatureType)
                : null,
            var operand => throw new InvalidOperationException(
                $"A {instruction.Operation} names its field by {operand.GetType().Name}, not by its instance or definition."),
        };
    }

    private static InstanceFieldPlace Place(FieldLayout layout, CliTypeIdentity type) => new(layout.Offset, layout.Size, type);
}
