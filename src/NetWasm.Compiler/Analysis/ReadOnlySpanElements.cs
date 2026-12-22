// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// What a constant span's element type is and how wide it is: pure functions of the type's identity.
internal static class ReadOnlySpanElements
{
    internal static bool TryGetReadOnlySpanElement(
        CliTypeIdentity type,
        out CliTypeIdentity elementType)
    {
        if (type.Shape == CliTypeShape.GenericInstantiation &&
            type.ElementType!.FullName == "System.ReadOnlySpan`1" &&
            type.TypeArguments.Length == 1)
        {
            elementType = type.TypeArguments[0];
            return true;
        }

        elementType = null!;
        return false;
    }

    // The size of a constant span's element: a primitive's, or an enum's underlying primitive's. Roslyn reads an enum's
    // constant elements from data as it does its underlying type's (RuntimeHelpers.CreateSpan<TEnum>). The enum is a
    // type argument, decoded from a reference when it is another assembly's (CoreLib's DayOfWeek), so its underlying
    // type comes from its definition (StackStorageTypes); read from the identity, such a span threw
    // PlatformNotSupportedException from CreateSpan.
    internal static bool TryGetElementSize(CliTypeIdentity type, ITypeDefinitionResolver typeDefinitions, out int size) =>
        TryGetPrimitiveSize(type, out size) ||
        type.IsValueType && StackStorageTypes.Of(type, typeDefinitions) is { Shape: CliTypeShape.Primitive } storage &&
        TryGetPrimitiveSize(storage, out size);

    internal static bool TryGetPrimitiveSize(CliTypeIdentity type, out int size)
    {
        size = type.CanonicalName switch
        {
            "primitive:bool" or "primitive:i1" or "primitive:u1" => 1,
            "primitive:char" or "primitive:i2" or "primitive:u2" => 2,
            "primitive:i4" or "primitive:u4" or "primitive:f4" => 4,
            "primitive:i8" or "primitive:u8" or "primitive:f8" => 8,
            _ => 0,
        };
        return size != 0;
    }
}
