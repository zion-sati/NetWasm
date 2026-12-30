// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

// A field of a struct whose locals split, which becomes a local of its own.
internal sealed record StructField(FieldInstanceModel Instance)
{
    public CliTypeIdentity Type => Instance.FieldType;
}

// How a struct's locals split: its instance fields, whether it declares its size, and how many locals the fields
// make (its leaves: one a scalar, a struct field's own leaves).
internal sealed record StructSplitShape(ImmutableArray<StructField> Fields, bool DeclaredSize, int Leaves);

internal interface IStructSplitShapes
{
    // The shape of a sequential struct whose instance fields are each a primitive or a reference a local can hold or a
    // struct that splits in its turn, holding few enough of those; null for a type whose locals stay whole.
    StructSplitShape? Shape(CliTypeIdentity type);
}

// Which struct types split into a local a field, the rule the struct replacer splits locals by and the rewrites that
// shape locals for it follow.
internal sealed class StructSplitShapes(ITypeDefinitionResolver typeDefinitions, IFieldRepository fields) : IStructSplitShapes
{
    // More fields than this are more locals than registers to keep them in.
    internal const int MaximumFields = 8;

    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public StructSplitShape? Shape(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (!type.IsValueType || type.Shape is not (CliTypeShape.Named or CliTypeShape.GenericInstantiation) ||
            type.ContainsGenericParameters)
        {
            return null;
        }
        // A v128 value holds Vector4, Quaternion and Plane whole.
        if (type.StackKind == CliValueKind.V128) return null;
        var definition = _typeDefinitions.ResolveTypeIdentity(type);
        // Vector types lower to SIMD values.
        if (definition.IsEnum || definition.LayoutKind == CliTypeLayoutKind.Explicit ||
            definition.InlineArrayLength != 0 ||
            definition.Namespace is "System.Runtime.Intrinsics" ||
            definition.Namespace == "System.Numerics" && definition.Name.StartsWith("Vector", StringComparison.Ordinal) ||
            definition.Namespace == "System" && definition.Name is "TypedReference" or "ArgIterator" or "RuntimeArgumentHandle")
        {
            return null;
        }
        var typeArguments = type.Shape == CliTypeShape.GenericInstantiation ? type.TypeArguments : [];
        var result = ImmutableArray.CreateBuilder<StructField>();
        var leaves = 0;
        foreach (var key in definition.Fields)
        {
            var field = _fields.GetField(key);
            if (field.IsStatic || field.IsLiteral) continue;
            // An enum is a scalar whichever name of the struct the program met first.
            var fieldType = StackStorageTypes.Settle(field.SignatureType.Substitute(typeArguments, []), _typeDefinitions);
            var fieldLeaves = Leaves(fieldType);
            if (fieldLeaves == 0 || (leaves += fieldLeaves) > MaximumFields) return null;
            result.Add(new(new(field, type, fieldType)));
        }
        return result.Count == 0 ? null : new(result.ToImmutable(), definition.DeclaredSize != 0, leaves);
    }

    // The locals a field of the type splits into: one for a scalar, those of a struct field's own fields (an
    // enumerator's span), and none for a field that keeps the struct whole. Only the outermost struct may declare its
    // size, which a whole read of it checks.
    private int Leaves(CliTypeIdentity type) =>
        IsScalar(type) ? 1 :
            type is { StackKind: CliValueKind.ValueType, Shape: not CliTypeShape.Modified } &&
                Shape(type) is { DeclaredSize: false } shape ? shape.Leaves : 0;

    // A byref field, as a span's reference, becomes a byref local, which the
    // root maps report as they report any other. A generic parameter's kind is
    // unknown, and a modified field keeps its memory semantics.
    private static bool IsScalar(CliTypeIdentity type) =>
        type.StackKind is CliValueKind.I4 or CliValueKind.I8 or CliValueKind.F4 or CliValueKind.F8 or
            CliValueKind.NativeInt or CliValueKind.ManagedReference or CliValueKind.ManagedAddress or CliValueKind.V128 &&
        type.Shape != CliTypeShape.Modified;
}
