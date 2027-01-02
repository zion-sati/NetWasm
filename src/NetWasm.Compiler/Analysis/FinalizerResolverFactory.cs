// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Analysis;

/// <summary>For a compile that asks about a few types and has no analysis to ask.</summary>
internal sealed class FinalizerResolverFactory(
    ITypeFinderFactory finders,
    ITypeIdentityResolverFactory identities,
    IMetadataIdentityBaseTypeResolverFactory baseTypes) : IFinalizerResolverFactory
{
    private readonly ITypeFinderFactory _finders = finders ?? throw new ArgumentNullException(nameof(finders));
    private readonly ITypeIdentityResolverFactory _identities = identities ?? throw new ArgumentNullException(nameof(identities));
    private readonly IMetadataIdentityBaseTypeResolverFactory _baseTypes = baseTypes ?? throw new ArgumentNullException(nameof(baseTypes));

    public IFinalizerResolver Create(MetadataCompilationSnapshot snapshot, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(metadata);
        return new FinalizerResolver(metadata.TypeDefinitions, metadata.Methods,
            new LayoutBaseTypeResolver(_finders.Create(snapshot), _identities.Create(snapshot), _baseTypes.Create(snapshot)));
    }
}
