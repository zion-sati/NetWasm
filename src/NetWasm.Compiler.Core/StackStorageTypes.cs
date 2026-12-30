// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core;

/// <summary>
/// The type a value type's values are stored as (an enum's underlying type), whichever identity of the type is held.
/// An enum decoded from another assembly's type reference carries no underlying type, yet equals the identity decoded
/// from its definition, and a memo or a set keeps whichever of the two it met first: an answer read from the identity
/// alone followed that order, which is thread timing once the analysis is parallel.
/// </summary>
public static class StackStorageTypes
{
    // The identity's own storage type, else an enum's underlying type from its definition; null for any other type.
    // A vector is no enum, and one made from its kind alone has no definition.
    public static CliTypeIdentity? Of(CliTypeIdentity type, ITypeDefinitionResolver definitions) =>
        type.StackStorageType ??
        (type is { IsValueType: true, StackKind: not CliValueKind.V128, Shape: CliTypeShape.Named or CliTypeShape.GenericInstantiation } &&
         definitions.ResolveTypeIdentity(type) is { IsEnum: true } definition
            ? definition.EnumUnderlyingType
            : null);

    // The type with its storage type, the same identity whichever of the two is held.
    public static CliTypeIdentity Settle(CliTypeIdentity type, ITypeDefinitionResolver definitions) =>
        Of(type, definitions) is { } storage ? type.WithStackStorageType(storage) : type;
}
