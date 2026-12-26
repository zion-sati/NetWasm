// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets;

// How the analysis follows values of a type.
internal enum FollowedType
{
    No,
    // An enum of 32 bits.
    Word,
    // A bool or a smaller enum: storing one keeps only its low bits.
    Narrow,
    // An object reference, as 0 for null, 2 for a box of a struct that may change and 1 for any other object.
    Reference,
}

// Bools, enums of 32 bits or fewer and, where asked for, object references.
internal sealed class FollowedTypeReader(ITypeDefinitionResolver typeDefinitions, bool followsReferences) : IFollowedTypeReader
{
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly Dictionary<CliTypeIdentity, FollowedType> _known = [];

    public FollowedType Read(CliTypeIdentity? type)
    {
        type = type?.Unmodified();
        if (type is null) return FollowedType.No;
        if (type.StackKind == CliValueKind.ManagedReference) return followsReferences ? FollowedType.Reference : FollowedType.No;
        if (!type.IsValueType || type.Shape is not (CliTypeShape.Primitive or CliTypeShape.Named)) return FollowedType.No;
        if (_known.TryGetValue(type, out var known)) return known;
        return _known[type] = type.Shape == CliTypeShape.Primitive
            ? type.CanonicalName == "primitive:bool" ? FollowedType.Narrow : FollowedType.No
            : Enum(type);
    }

    private FollowedType Enum(CliTypeIdentity type)
    {
        var definition = _typeDefinitions.ResolveTypeIdentity(type);
        if (!definition.IsEnum || definition.EnumUnderlyingType.StackKind != CliValueKind.I4) return FollowedType.No;
        return definition.EnumUnderlyingType.CanonicalName is "primitive:i4" or "primitive:u4"
            ? FollowedType.Word
            : FollowedType.Narrow;
    }
}
