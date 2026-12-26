// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.TypeFacts;

// Beside the types another classifier counts, a class no type of the program extends, whatever the instantiation: every
// type an object can have is one the program declares. The declared types are read once, when first asked.
internal sealed class UnextendedClassClassifier : ISoleRuntimeTypeClassifier
{
    private readonly ISoleRuntimeTypeClassifier _sole;
    private readonly ITypeDefinitionResolver _typeDefinitions;
    private readonly ITypeIdentityResolver _identities;
    private readonly IBaseTypeIdentityResolver _bases;
    private readonly Lazy<HashSet<EntityKey>> _extended;

    public UnextendedClassClassifier(
        ISoleRuntimeTypeClassifier sole,
        ImmutableArray<TypeDefinitionModel> declared,
        ITypeDefinitionResolver typeDefinitions,
        ITypeIdentityResolver identities,
        IBaseTypeIdentityResolver bases)
    {
        _sole = sole ?? throw new ArgumentNullException(nameof(sole));
        _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
        _identities = identities ?? throw new ArgumentNullException(nameof(identities));
        _bases = bases ?? throw new ArgumentNullException(nameof(bases));
        _extended = new(() => Extended(declared));
    }

    public bool IsSole(CliTypeIdentity type) =>
        _sole.IsSole(type) ||
        type is { IsValueType: false, Shape: CliTypeShape.Named or CliTypeShape.GenericInstantiation } &&
        _typeDefinitions.ResolveTypeIdentity(type) is { IsInterface: false, IsAbstract: false, IsSealed: false, IsValueType: false } definition &&
        !_extended.Value.Contains(definition.Key);

    private HashSet<EntityKey> Extended(ImmutableArray<TypeDefinitionModel> declared)
    {
        var extended = new HashSet<EntityKey>();
        foreach (var type in declared)
        {
            if (Base(type) is { } extends) extended.Add(extends);
        }
        return extended;
    }

    // A class whose base is in an assembly the program does not have cannot be loaded, so no object is one.
    private EntityKey? Base(TypeDefinitionModel type)
    {
        try
        {
            return _bases.GetBaseTypeIdentity(_identities.GetTypeIdentity(type.Key)) is { } extends
                ? _typeDefinitions.ResolveTypeIdentity(extends).Key
                : null;
        }
        catch (CompilerException)
        {
            return null;
        }
    }
}
