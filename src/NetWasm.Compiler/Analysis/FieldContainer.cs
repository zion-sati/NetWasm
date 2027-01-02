// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis;

// Where a field a method reads lives, as a store elsewhere may change it: in a value the slot itself holds, which only a
// store to the slot changes; in an object or a static, which a store naming another field or place leaves alone and one
// through a managed pointer may change, as the pointer may be one to that field seen as another type
// (Unsafe.As, MemoryMarshal.Cast); or behind a pointer, which any store may change. The kinds are ordered so that a
// store changes the fields of one kind and of every later one.
internal enum FieldContainer
{
    Slot,
    Object,
    Pointed,
}

internal interface IFieldContainers
{
    // Where a field read through the slot lives.
    FieldContainer Of(CilMethodBody body, Slot owner, CilOperand operand);
}

// A class's field lives in an object. A value type's lives in the slot where it holds a value, and behind a pointer where
// it may hold one.
internal sealed class FieldContainers(IFieldDeclaringTypeReader declaringTypes, ISlotDeclaredTypeReader slots) : IFieldContainers
{
    private readonly IFieldDeclaringTypeReader _declaringTypes = declaringTypes ?? throw new ArgumentNullException(nameof(declaringTypes));
    private readonly ISlotDeclaredTypeReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));

    public FieldContainer Of(CilMethodBody body, Slot owner, CilOperand operand) =>
        _declaringTypes.Read(operand) is { IsValueType: false } ? FieldContainer.Object
        : MayPoint(_slots.Read(body, owner)) ? FieldContainer.Pointed
        : FieldContainer.Slot;

    // A managed or unmanaged pointer, a modified type (an `in` parameter's byref), a native integer, which ldfld takes
    // as an address, or a type the body does not give (a struct method's `this`); not a value or an object.
    private static bool MayPoint(CliTypeIdentity? type) => type is null || type.StackKind == CliValueKind.NativeInt ||
        type.Shape is not (CliTypeShape.Primitive or CliTypeShape.Named or CliTypeShape.GenericInstantiation or
            CliTypeShape.SzArray or CliTypeShape.Array or CliTypeShape.GenericTypeParameter or
            CliTypeShape.GenericMethodParameter);
}
