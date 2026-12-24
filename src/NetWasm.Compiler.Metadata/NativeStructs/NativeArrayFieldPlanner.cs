// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.NativeStructs;

// A ByValArray of blittable primitives, booleans (4-byte BOOL by default, one byte with U1 or I1), characters (one ANSI
// byte each unless the structure is Unicode or the subtype says U2 or I2), enums or structures; an array without
// ByValArray is one desktop .NET rejects.
internal sealed class NativeArrayFieldPlanner : INativeFieldPlanner
{
    private readonly INativeStructSource _structs;

    public NativeArrayFieldPlanner(
        INativeStructSource structs)
    {
        _structs = structs ?? throw new ArgumentNullException(nameof(structs));
    }

    public PlannedNativeField? Plan(NativeFieldDeclaration field, NativeStructPass pass, INativeStructTypePlanner types)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(pass);
        ArgumentNullException.ThrowIfNull(types);
        if (field.Field.MarshalAs != UnmanagedType.ByValArray || field.Field.MarshalAsSizeConst is not { } count)
        {
            pass.Rejected = field.Field.MarshalAs is null;
            return null;
        }
        var element = field.Type.ElementType!;
        var subtype = field.Field.MarshalAsArraySubType;
        switch (element.CanonicalName)
        {
            case "primitive:bool":
                return subtype switch
                {
                    null or UnmanagedType.Bool => Inline(NativeReferenceKind.ArrayBoolean, 4),
                    UnmanagedType.U1 or UnmanagedType.I1 => Inline(NativeReferenceKind.ArrayBoolean, 1),
                    _ => null,
                };
            case "primitive:char":
                return subtype is UnmanagedType.U2 or UnmanagedType.I2 || subtype is null && field.Unicode
                    ? Inline(NativeReferenceKind.ArrayCopy, 2)
                    : subtype is null or UnmanagedType.U1 or UnmanagedType.I1
                        ? Inline(NativeReferenceKind.ArrayAnsi, 1)
                        : null;
        }
        if (subtype is not null)
            return null;
        if (element.IsValueType && element.Shape == CliTypeShape.Named && _structs.Describe(element) is { Definition: var definition })
        {
            // An enum's elements are its underlying values, read back into an array of the enum.
            if (definition.IsEnum)
                return NativePrimitiveSizes.Of(definition.EnumUnderlyingType, pass.PointerSize) is > 0 and var underlying ? Inline(NativeReferenceKind.ArrayEnum, underlying) : null;
            // A structure's elements are laid out one after another at its own layout's size and alignment.
            return types.Plan(element, pass) is { } structure
                ? field.Planned(count * structure.Size, structure.Alignment,
                    new(NativeReferenceKind.ArrayStructure, count, element, structure.Size))
                : null;
        }
        return element.Shape == CliTypeShape.Primitive && NativePrimitiveSizes.Of(element, pass.PointerSize) is > 0 and var size
            ? Inline(NativeReferenceKind.ArrayCopy, size)
            : null;

        PlannedNativeField? Inline(NativeReferenceKind kind, int elementSize) =>
            field.Planned(count * elementSize, elementSize, new(kind, count, element, elementSize));
    }
}
