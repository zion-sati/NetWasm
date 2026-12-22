// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

// Marshal's structure members receive the types the program names, boxed values of the value types it allocates, and the
// formatted classes (sequential or explicit) it allocates.
internal sealed class StructMarshallingTypeFinder(ITypeDefinitionResolver typeDefinitions) : IStructMarshallingTypeFinder
{
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));

    public ImmutableArray<CliTypeIdentity> Find(IntrinsicRootSources sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        return [.. sources.Handles.Where(IsCandidate)
            .Concat(sources.Allocated.Where(type => (type.IsValueType || IsFormattedClass(type)) && IsCandidate(type)))
            .Distinct()
            .OrderBy(type => type.CanonicalName, StringComparer.Ordinal)];
    }

    // Upstream rejects generic types before reading interop data, so only non-generic named types
    // and the primitive value types can carry a descriptor.
    private static bool IsCandidate(CliTypeIdentity type) =>
        type.Shape == CliTypeShape.Named && !type.ContainsGenericParameters ||
        type.Shape == CliTypeShape.Primitive && type.IsValueType &&
            type.CanonicalName is not ("primitive:void" or "primitive:typedref");

    private bool IsFormattedClass(CliTypeIdentity type) =>
        type.Shape == CliTypeShape.Named && !type.ContainsGenericParameters &&
        _typeDefinitions.ResolveTypeIdentity(type) is { IsInterface: false, LayoutKind: not CliTypeLayoutKind.Auto };
}
