// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

internal interface IPlainStructSizes
{
    // The size in bytes of a struct whose bytes are all its fields' values and none a reference; null for any other type.
    int? Size(CliTypeIdentity type);
}

// A sequential struct that flattens, through its instance fields and theirs, to primitives of one width (as Matrix4x4
// to sixteen floats, its Impl to eight ulongs, two in each Vector128 half) has no padding: the value layout aligns each
// field to its alignment, which for such a field, a primitive or a struct of them, is that width, so every field starts
// where the one before it ends, and the size is the count times the width. A declared size other than
// that total, explicit layout, packing, an inline array, a native-sized integer (its width is the target's), a pointer,
// a reference or a field of a generic parameter's type gives no size. The managed optimizer runs before value layouts
// exist, so this is the rule that matches them without them.
internal sealed class PlainStructSizes(ITypeDefinitionResolver typeDefinitions, IFieldRepository fields) : IPlainStructSizes
{
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public int? Size(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation &&
            Leaves(type) is { Width: > 0 } leaves ? leaves.Count * leaves.Width : null;
    }

    // The primitives a struct flattens to, by width and count; a width of zero where they differ or a field has none.
    private (int Width, int Count) Leaves(CliTypeIdentity type)
    {
        if (!type.IsValueType || type.ContainsGenericParameters) return default;
        var definition = _typeDefinitions.ResolveTypeIdentity(type);
        if (definition.LayoutKind == CliTypeLayoutKind.Explicit || definition.PackingSize != 0 ||
            definition.InlineArrayLength != 0)
        {
            return default;
        }
        var typeArguments = type.Shape == CliTypeShape.GenericInstantiation ? type.TypeArguments : [];
        var width = 0;
        var count = 0;
        foreach (var key in definition.Fields)
        {
            var field = _fields.GetField(key);
            if (field.IsStatic || field.IsLiteral) continue;
            var fieldType = field.SignatureType.Substitute(typeArguments, []);
            var (fieldWidth, fieldCount) = fieldType.Shape switch
            {
                CliTypeShape.Primitive => (Width(fieldType), 1),
                CliTypeShape.Named or CliTypeShape.GenericInstantiation => Leaves(fieldType),
                _ => default,
            };
            if (fieldWidth == 0 || width != 0 && fieldWidth != width) return default;
            width = fieldWidth;
            count += fieldCount;
        }
        return count == 0 || definition.DeclaredSize != 0 && definition.DeclaredSize != count * width
            ? default
            : (width, count);
    }

    private static int Width(CliTypeIdentity primitive) => primitive.CanonicalName switch
    {
        "primitive:bool" or "primitive:i1" or "primitive:u1" => 1,
        "primitive:char" or "primitive:i2" or "primitive:u2" => 2,
        "primitive:i4" or "primitive:u4" or "primitive:f4" => 4,
        "primitive:i8" or "primitive:u8" or "primitive:f8" => 8,
        _ => 0,
    };
}
