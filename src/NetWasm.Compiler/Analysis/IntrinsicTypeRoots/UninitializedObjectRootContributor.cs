// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

// GetUninitializedObject creates the types the program names or already allocates, as native AOT creates only types it
// has seen constructed.
internal sealed class UninitializedObjectRootContributor(
    INullableTypeResolver nullableTypes,
    ITypeDefinitionResolver typeDefinitions) : IIntrinsicRootContributor
{
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ?? throw new ArgumentNullException(nameof(nullableTypes));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));

    public void Contribute(IntrinsicRootSources sources, RuntimeIntrinsicTypeRoots roots)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(roots);
        if (!sources.Demands.AllocateUninitialized) return;
        roots.UninitializedObjectTypes.UnionWith(
            sources.Handles.Concat(sources.Allocated).Select(UninitializedObjectType).OfType<CliTypeIdentity>());
    }

    // Upstream rejects abstract types, interfaces, strings, arrays, pointers, byref-like and open
    // types before allocating, and creates T for Nullable<T>.
    private CliTypeIdentity? UninitializedObjectType(CliTypeIdentity type)
    {
        if (type.ContainsGenericParameters)
            return null;
        type = _nullableTypes.Resolve(type) ?? type;
        switch (type.Shape)
        {
            case CliTypeShape.Primitive:
                return type.CanonicalName is "primitive:void" or "primitive:string" or "primitive:typedref"
                    ? null : type;
            case CliTypeShape.Named:
            case CliTypeShape.GenericInstantiation:
                var definition = _typeDefinitions.ResolveTypeIdentity(type);
                return definition.IsInterface || definition.IsAbstract || definition.IsByRefLike ||
                    type.Shape == CliTypeShape.Named && definition.GenericArity != 0
                    ? null : type;
            default:
                return null;
        }
    }
}
