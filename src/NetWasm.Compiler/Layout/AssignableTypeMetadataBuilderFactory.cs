// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Layout;

internal interface IAssignableTypeMetadataBuilderFactory
{
    IAssignableTypeMetadataBuilder Create(
        MetadataCompilationSnapshot metadata,
        ITypeFinder typeFinder,
        ITypeDefinitionResolver typeDefinitions,
        ITypeIdentityResolver identities,
        IMetadataIdentityBaseTypeResolver identityBaseTypes,
        IEnumerable<(CliTypeIdentity Type, int TypeId)> registered);
}

internal sealed class AssignableTypeMetadataBuilderFactory(
    IImplementedInterfaceResolverFactory implementedInterfaces,
    IUnrememberedTypeRelationshipClassifierFactory relationships,
    ITypeRelationshipKeyResolverFactory relationshipKeys) :
    IAssignableTypeMetadataBuilderFactory
{
    private readonly ITypeRelationshipKeyResolverFactory _relationshipKeys = relationshipKeys ??
        throw new ArgumentNullException(nameof(relationshipKeys));
    private readonly IImplementedInterfaceResolverFactory _implementedInterfaces =
        implementedInterfaces ?? throw new ArgumentNullException(nameof(implementedInterfaces));
    private readonly IUnrememberedTypeRelationshipClassifierFactory _relationships = relationships ??
        throw new ArgumentNullException(nameof(relationships));

    public IAssignableTypeMetadataBuilder Create(
        MetadataCompilationSnapshot metadata,
        ITypeFinder typeFinder,
        ITypeDefinitionResolver typeDefinitions,
        ITypeIdentityResolver identities,
        IMetadataIdentityBaseTypeResolver identityBaseTypes,
        IEnumerable<(CliTypeIdentity Type, int TypeId)> registered)
    {
        var interfaces = _implementedInterfaces.Create(metadata);
        var baseTypes = new LayoutBaseTypeResolver(typeFinder, identities, identityBaseTypes);
        var relationshipClassifier = _relationships.Create(
            typeFinder,
            typeDefinitions,
            identities,
            interfaces,
            baseTypes);
        return new AssignableTypeMetadataBuilder(
            typeDefinitions,
            relationshipClassifier,
            _relationshipKeys.Create(typeFinder, typeDefinitions, identities, interfaces, baseTypes),
            registered);
    }
}

internal sealed class EmptyAssignableTypeMetadataBuilder : IAssignableTypeMetadataBuilder
{
    public static EmptyAssignableTypeMetadataBuilder Instance { get; } = new();

    private EmptyAssignableTypeMetadataBuilder()
    {
    }

    public ImmutableArray<int> Build(CliTypeIdentity candidate) => [];
}
