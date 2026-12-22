// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis;

// The kind of value a field lives in. A store of a whole value of a value type (an array element, a field, a static or
// an address-taken slot holding one) writes memory a managed pointer may point into, so it may change a field read
// through a slot holding the pointer: a struct's store any field of a value type, and a primitive's store only the
// field of a primitive's own value (a `ref int` read as Int32's m_value). The kinds are ordered so that a store changes
// the fields of the kind it overwrites and of every later one; an object's fields live on the heap, where no value is
// stored whole.
internal enum FieldContainer
{
    Object,
    Struct,
    Primitive,
    Unknown,
}

internal interface IFieldContainers
{
    // The kind of value a field read through the slot lives in, as a store of a whole value elsewhere may change it:
    // Object when the slot holds a value or an object, which only a store to the slot changes, and the kind of the
    // field's declaring type when it may hold a pointer.
    FieldContainer Of(CilMethodBody body, Slot owner, CilOperand operand);
}

// The kind from the definition of the field's declaring type: an enum's value lives in a primitive's storage, and an
// element store of its underlying type may overwrite it, as an int[] may be an enum's array.
internal sealed class FieldContainers(ITypeRepository types, IFieldRepository fields, ISlotDeclaredTypeReader slots) : IFieldContainers
{
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ISlotDeclaredTypeReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));

    public FieldContainer Of(CilMethodBody body, Slot owner, CilOperand operand) =>
        MayPoint(_slots.Read(body, owner)) ? Of(operand) : FieldContainer.Object;

    // A managed or unmanaged pointer, a modified type (an `in` parameter's byref), a native integer, which ldfld takes
    // as an address, or a type the body does not give (a struct method's `this`); not a value or an object.
    private static bool MayPoint(CliTypeIdentity? type) => type is null || type.StackKind == CliValueKind.NativeInt ||
        type.Shape is not (CliTypeShape.Primitive or CliTypeShape.Named or CliTypeShape.GenericInstantiation or
            CliTypeShape.SzArray or CliTypeShape.Array or CliTypeShape.GenericTypeParameter or
            CliTypeShape.GenericMethodParameter);

    private FieldContainer Of(CilOperand operand) => operand switch
    {
        CilOperand.FieldInstance { Value.Definition.DeclaringType: var declaring } => Of(_types.GetTypeDefinition(declaring)),
        CilOperand.Entity { Key: var key } => Of(_types.GetTypeDefinition(_fields.GetField(key).DeclaringType)),
        _ => FieldContainer.Unknown,
    };

    private static FieldContainer Of(TypeDefinitionModel type) =>
        !type.IsValueType ? FieldContainer.Object
        : type.IsEnum || CliTypeIdentity.Named(type.Key.Assembly, type.Namespace, type.Name, true).Shape == CliTypeShape.Primitive
            ? FieldContainer.Primitive
            : FieldContainer.Struct;
}
