// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class ClosedTypePropertyAnswerer(ITypeDefinitionResolver types) : IClosedTypePropertyAnswerer
{
    private readonly ITypeDefinitionResolver _types = types ?? throw new ArgumentNullException(nameof(types));

    // The types Type.IsPrimitive reports, as signature primitives and by their full names.
    private static readonly FrozenSet<string> PrimitiveNames = FrozenSet.Create(StringComparer.Ordinal,
        "primitive:bool", "primitive:char", "primitive:i1", "primitive:u1", "primitive:i2", "primitive:u2",
        "primitive:i4", "primitive:u4", "primitive:i8", "primitive:u8", "primitive:f4", "primitive:f8",
        "primitive:nativeint", "primitive:nativeuint", "System.Boolean", "System.Char", "System.SByte", "System.Byte",
        "System.Int16", "System.UInt16", "System.Int32", "System.UInt32", "System.Int64", "System.UInt64",
        "System.IntPtr", "System.UIntPtr", "System.Single", "System.Double");

    public bool Answer(string property, CliTypeIdentity type)
    {
        type = type.Unmodified();
        return property switch
        {
            // A pointer, function pointer or by-reference type holds a value but is no value type, as .NET reports it.
            "get_IsValueType" => type.IsValueType && type.Shape is not
                (CliTypeShape.UnmanagedPointer or CliTypeShape.FunctionPointer or CliTypeShape.ManagedByReference),
            "get_IsEnum" => HasDefinition(type) && _types.ResolveTypeIdentity(type).IsEnum,
            // A generic definition is a generic type as much as its instantiations are.
            "get_IsGenericType" => type.Shape == CliTypeShape.GenericInstantiation ||
                type.Shape == CliTypeShape.Named && _types.ResolveTypeIdentity(type).GenericArity != 0,
            "get_IsPrimitive" => type.Shape switch
            {
                CliTypeShape.Primitive => PrimitiveNames.Contains(type.CanonicalName),
                // A named type always has its full name.
                CliTypeShape.Named => PrimitiveNames.Contains(type.FullName!),
                _ => false,
            },
            // TypedReference is byref-like, as .NET reports it.
            _ => type.Shape == CliTypeShape.Primitive
                ? type.CanonicalName == "primitive:typedref"
                : HasDefinition(type) && _types.ResolveTypeIdentity(type).IsByRefLike,
        };
    }

    private static bool HasDefinition(CliTypeIdentity type) =>
        type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation;
}
