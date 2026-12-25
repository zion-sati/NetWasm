// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.TypeFacts;

// Adds the interfaces to a classifier of classes. A reference declared as an interface holds an object cast to it, and in a
// program that declares a class implementing IDynamicInterfaceCastable that may be one of its objects, whose class does not
// implement the interface: the dispatch DynamicCastBodyRewriter writes asks exactly that of a reference declared so.
internal sealed class InterfaceCastableClassifier(
    IDynamicCastableClassifier classes,
    ImmutableArray<TypeDefinitionModel> declared,
    ITypeDefinitionResolver typeDefinitions,
    ITypeIdentityResolver identities) : IDynamicCastableClassifier
{
    private readonly IDynamicCastableClassifier _classes = classes ?? throw new ArgumentNullException(nameof(classes));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly Lazy<bool> _declaresOne = new(AnyCastable(classes, declared, identities ?? throw new ArgumentNullException(nameof(identities))));

    public bool IsCastable(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation &&
            _typeDefinitions.ResolveTypeIdentity(type).IsInterface
            ? _declaresOne.Value
            : _classes.IsCastable(type);
    }

    private static Func<bool> AnyCastable(
        IDynamicCastableClassifier classes, ImmutableArray<TypeDefinitionModel> declared, ITypeIdentityResolver identities) =>
        () => declared.Any(type => type is { IsInterface: false, IsValueType: false } && classes.IsCastable(identities.GetTypeIdentity(type.Key)));
}
