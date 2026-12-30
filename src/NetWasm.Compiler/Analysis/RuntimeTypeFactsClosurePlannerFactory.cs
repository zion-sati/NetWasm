// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal sealed class RuntimeTypeFactsClosurePlannerFactory(
    IBaseTypeResolverFactory bases,
    ITypeFinderFactory types,
    IBaseTypeIdentityResolverFactory identityBases,
    ITypeIdentityResolverFactory identities,
    IImplementedInterfaceResolverFactory interfaces,
    INullableTypeResolver nullableTypes) : IRuntimeTypeFactsClosurePlannerFactory
{
    private readonly IBaseTypeResolverFactory _bases = bases ?? throw new ArgumentNullException(nameof(bases));
    private readonly ITypeFinderFactory _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IBaseTypeIdentityResolverFactory _identityBases = identityBases ?? throw new ArgumentNullException(nameof(identityBases));
    private readonly ITypeIdentityResolverFactory _identities = identities ?? throw new ArgumentNullException(nameof(identities));
    private readonly IImplementedInterfaceResolverFactory _interfaces = interfaces ?? throw new ArgumentNullException(nameof(interfaces));
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ?? throw new ArgumentNullException(nameof(nullableTypes));

    public IRuntimeTypeFactsClosurePlanner Create(MetadataCompilationSnapshot snapshot, ITypeDefinitionResolver definitions)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(definitions);
        var identities = _identities.Create(snapshot);
        return new RuntimeTypeFactsClosurePlanner(_bases.Create(_types.Create(snapshot), identities, _identityBases.Create(snapshot)),
            definitions, identities, _interfaces.Create(snapshot), _nullableTypes);
    }
}
