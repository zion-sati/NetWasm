// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.NativeStructs;

// A scalar, a pointer, an enum or a nested struct; a structure's reference field goes to its own planner.
internal sealed class NativeFieldPlanner : INativeFieldPlanner
{
    private readonly INativeStructSource _structs;
    private readonly INativeFieldPlanner _references;

    public NativeFieldPlanner(
        INativeStructSource structs,
        INativeFieldPlanner references)
    {
        _structs = structs ?? throw new ArgumentNullException(nameof(structs));
        _references = references ?? throw new ArgumentNullException(nameof(references));
    }

    public PlannedNativeField? Plan(NativeFieldDeclaration field, NativeStructPass pass, INativeStructTypePlanner types)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(pass);
        ArgumentNullException.ThrowIfNull(types);
        var type = field.Type;
        var marshalAs = field.Field.MarshalAs;
        if (NativeScalarMarshalling.Converts(type))
        {
            var attributes = field.Unicode ? MethodImportAttributes.CharSetUnicode : MethodImportAttributes.CharSetAnsi;
            if (NativeScalarMarshalling.Form(type, marshalAs, attributes) is not { } form)
                return null;
            var width = NativePrimitiveSizes.Of(form.Native, pass.PointerSize);
            return new(new(field.Field, type, 0, width, form, null), width);
        }
        if (marshalAs is not null && type.Shape == CliTypeShape.Primitive &&
            NativeScalarMarshalling.Mismatch(type, marshalAs) is not null)
        {
            return null;
        }
        if (type.Shape is CliTypeShape.UnmanagedPointer or CliTypeShape.FunctionPointer)
            return field.Planned(pass.PointerSize, pass.PointerSize);
        if (!type.IsValueType && pass.Structure)
            return _references.Plan(field, pass, types);
        if (type.Shape == CliTypeShape.Primitive)
            return Scalar(field, NativePrimitiveSizes.Of(type, pass.PointerSize));
        if (!type.IsValueType || type.Shape != CliTypeShape.Named || _structs.Describe(type) is not { Definition: var definition })
            return null;
        if (definition.IsEnum)
            return Scalar(field, NativePrimitiveSizes.Of(definition.EnumUnderlyingType, pass.PointerSize));
        if (types.Plan(type, pass) is not { } nested)
            return null;
        // A nested struct that converts nothing is blittable: its managed value is its native copy.
        return new(new(field.Field, type, 0, nested.Size, null, nested.Converts ? nested : null), nested.Alignment);
    }

    private static PlannedNativeField? Scalar(NativeFieldDeclaration field, int size) => size > 0 ? field.Planned(size, size) : null;
}
