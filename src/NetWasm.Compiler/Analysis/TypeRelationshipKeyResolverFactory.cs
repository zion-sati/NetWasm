// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal sealed class TypeRelationshipKeyResolverFactory(ITypeRelationshipKeyCacheProvider caches) : ITypeRelationshipKeyResolverFactory
{
    private readonly ITypeRelationshipKeyCacheProvider _caches = caches ?? throw new ArgumentNullException(nameof(caches));

    public ITypeRelationshipKeyResolver Create(
        ITypeFinder types,
        ITypeDefinitionResolver typeDefinitions,
        ITypeIdentityResolver identities,
        IImplementedInterfaceResolver interfaces,
        IBaseTypeResolver baseTypes) =>
        new TypeRelationshipKeyResolver(types, typeDefinitions, identities, interfaces, baseTypes,
            new ReducedArrayElementResolver(typeDefinitions), _caches.Get());
}
