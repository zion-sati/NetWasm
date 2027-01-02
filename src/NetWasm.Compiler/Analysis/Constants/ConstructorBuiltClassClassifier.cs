// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Constants;

// A class with automatic layout that derives from none of the types whose objects are built without IL.
internal sealed class ConstructorBuiltClassClassifier(
    ITypeIdentityResolver typeIdentities,
    ITypeDefinitionResolver typeDefinitions,
    IBaseTypeResolver baseTypes) : IConstructorBuiltClassClassifier
{
    private readonly ITypeIdentityResolver _typeIdentities = typeIdentities ?? throw new ArgumentNullException(nameof(typeIdentities));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IBaseTypeResolver _baseTypes = baseTypes ?? throw new ArgumentNullException(nameof(baseTypes));
    private readonly Dictionary<EntityKey, bool> _known = [];

    public bool Classify(EntityKey type)
    {
        if (_known.TryGetValue(type, out var built)) return built;
        var identity = _typeIdentities.GetTypeIdentity(type);
        var definition = _typeDefinitions.ResolveTypeIdentity(identity);
        built = !definition.IsValueType && !definition.IsInterface && definition.LayoutKind == CliTypeLayoutKind.Auto;
        for (CliTypeIdentity? current = identity; built && current is not null; current = _baseTypes.Resolve(current))
        {
            var link = _typeDefinitions.ResolveTypeIdentity(current);
            built = !InstanceFieldDefaults.BuiltWithoutIL.Contains(link.FullName);
            // A generic definition's base type is resolved through its instantiation over its own parameters.
            if (link.GenericArity != 0 && current.Shape != CliTypeShape.GenericInstantiation)
            {
                current = CliTypeIdentity.GenericInstantiation(current,
                    [.. Enumerable.Range(0, link.GenericArity).Select(index => CliTypeIdentity.GenericParameter(false, index))]);
            }
        }

        _known.Add(type, built);
        return built;
    }
}
