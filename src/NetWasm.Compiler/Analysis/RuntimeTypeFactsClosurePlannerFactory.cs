// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Analysis;

/// <summary>For a compile that asks about a few types and has no analysis to ask.</summary>
internal sealed class RuntimeTypeFactsClosurePlannerFactory(
    ITypeFinderFactory finders,
    ITypeIdentityResolverFactory identities,
    IMetadataIdentityBaseTypeResolverFactory baseTypes,
    IImplementedInterfaceResolverFactory interfaces,
    INullableTypeResolver nullableTypes) : IRuntimeTypeFactsClosurePlannerFactory
{
    private readonly ITypeFinderFactory _finders = finders ?? throw new ArgumentNullException(nameof(finders));
    private readonly ITypeIdentityResolverFactory _identities = identities ?? throw new ArgumentNullException(nameof(identities));
    private readonly IMetadataIdentityBaseTypeResolverFactory _baseTypes = baseTypes ?? throw new ArgumentNullException(nameof(baseTypes));
    private readonly IImplementedInterfaceResolverFactory _interfaces = interfaces ?? throw new ArgumentNullException(nameof(interfaces));
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ?? throw new ArgumentNullException(nameof(nullableTypes));

    public IRuntimeTypeFactsClosurePlanner Create(MetadataCompilationSnapshot snapshot, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(metadata);
        var identities = _identities.Create(snapshot);
        return new RuntimeTypeFactsClosurePlanner(new LayoutBaseTypeResolver(_finders.Create(snapshot), identities, _baseTypes.Create(snapshot)),
            metadata.TypeDefinitions, identities, _interfaces.Create(snapshot), _nullableTypes);
    }
}
