// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Layout;

internal sealed class LayoutBaseTypeResolverFactory(ITypeFinderFactory finders, ITypeIdentityResolverFactory identities,
    IMetadataIdentityBaseTypeResolverFactory baseTypes) : ILayoutBaseTypeResolverFactory
{
    private readonly ITypeFinderFactory _finders = finders ?? throw new ArgumentNullException(nameof(finders));
    private readonly ITypeIdentityResolverFactory _identities = identities ?? throw new ArgumentNullException(nameof(identities));
    private readonly IMetadataIdentityBaseTypeResolverFactory _baseTypes = baseTypes ?? throw new ArgumentNullException(nameof(baseTypes));

    public IBaseTypeResolver Create(MetadataCompilationSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return new LayoutBaseTypeResolver(_finders.Create(snapshot), _identities.Create(snapshot), _baseTypes.Create(snapshot));
    }
}
