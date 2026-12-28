// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.TypeFacts;

// Beside the types another classifier counts, a class no type of the program extends: every type an object can have is one
// the program declares, or an instantiation of one. A type extends only the instantiation its base names, as a class of
// orders does List<Order>, and every one its own type parameters could make of it. Whether anything makes an object of the
// type isn't asked, as code not analyzed yet may, or reflection. A reference Unsafe.As passes off as another class is of
// that class no more than on desktop .NET. The declared types are read once, when first asked.
internal sealed class UnextendedClassClassifier : ISoleRuntimeTypeClassifier
{
    private readonly ISoleRuntimeTypeClassifier _sole;
    private readonly ITypeDefinitionResolver _typeDefinitions;
    private readonly ITypeIdentityResolver _identities;
    private readonly IBaseTypeIdentityResolver _bases;
    private readonly Lazy<ILookup<EntityKey, CliTypeIdentity>> _extended;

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
        !_extended.Value[definition.Key].Any(extended => MayBe(extended, type));

    private ILookup<EntityKey, CliTypeIdentity> Extended(ImmutableArray<TypeDefinitionModel> declared) =>
        declared.Select(Base).OfType<(EntityKey Key, CliTypeIdentity Type)>().ToLookup(static extended => extended.Key, static extended => extended.Type);

    // An argument the extending type has yet to be given could make any type.
    private static bool MayBe(CliTypeIdentity extended, CliTypeIdentity type) =>
        extended.TypeArguments.Length != type.TypeArguments.Length ||
        extended.TypeArguments.Zip(type.TypeArguments).All(static pair =>
            pair.First.ContainsGenericParameters || pair.First.Unmodified().Equals(pair.Second.Unmodified()));

    // A class whose base is in an assembly the program does not have cannot be loaded, so no object is one.
    private (EntityKey Key, CliTypeIdentity Type)? Base(TypeDefinitionModel type)
    {
        try
        {
            return _bases.GetBaseTypeIdentity(_identities.GetTypeIdentity(type.Key)) is { } extends
                ? (_typeDefinitions.ResolveTypeIdentity(extends).Key, extends)
                : null;
        }
        catch (CompilerException)
        {
            return null;
        }
    }
}
