// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Analysis.Attributes;

internal sealed class AttributeTypeFilterFactory(
    IUnrememberedTypeRelationshipClassifierFactory relationships,
    IImplementedInterfaceResolverFactory interfaces,
    IMetadataIdentityBaseTypeResolverFactory baseTypes,
    ITypeFinderFactory finders,
    ITypeIdentityResolverFactory identities) : IAttributeTypeFilterFactory
{
    private readonly IUnrememberedTypeRelationshipClassifierFactory _relationships = relationships ?? throw new ArgumentNullException(nameof(relationships));
    private readonly IImplementedInterfaceResolverFactory _interfaces = interfaces ?? throw new ArgumentNullException(nameof(interfaces));
    private readonly IMetadataIdentityBaseTypeResolverFactory _baseTypes = baseTypes ?? throw new ArgumentNullException(nameof(baseTypes));
    private readonly ITypeFinderFactory _finders = finders ?? throw new ArgumentNullException(nameof(finders));
    private readonly ITypeIdentityResolverFactory _identities = identities ?? throw new ArgumentNullException(nameof(identities));

    public IAttributeTypeFilter Create(MetadataCompilationSnapshot snapshot, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(metadata);
        var (finder, identities) = (_finders.Create(snapshot), _identities.Create(snapshot));
        var bases = new LayoutBaseTypeResolver(finder, identities, _baseTypes.Create(snapshot));
        return new AttributeTypeFilter(_relationships.Create(finder, metadata.TypeDefinitions, identities, _interfaces.Create(snapshot), bases),
            bases, metadata.TypeDefinitions);
    }
}
