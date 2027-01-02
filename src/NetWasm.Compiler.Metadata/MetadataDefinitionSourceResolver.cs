// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

internal sealed class MetadataDefinitionSourceResolver(IMetadataAssemblyResolver assemblies,
    IReadOnlyDictionary<EntityKey, MetadataAssemblySnapshot> older) : IMetadataDefinitionSourceResolver
{
    private readonly IMetadataAssemblyResolver _assemblies = assemblies ?? throw new ArgumentNullException(nameof(assemblies));
    private readonly IReadOnlyDictionary<EntityKey, MetadataAssemblySnapshot> _older = older ?? throw new ArgumentNullException(nameof(older));

    public MetadataAssemblySnapshot Resolve(EntityKey definition) =>
        _older.TryGetValue(definition, out var source) ? source : _assemblies.Resolve(definition.Assembly);
}
