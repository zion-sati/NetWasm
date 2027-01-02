// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata;

internal static class MetadataDefinitionSourceResolverFactory
{
    internal static IMetadataDefinitionSourceResolver Create(MetadataCompilationMaterialization compilation, IMetadataAvailabilityValidator availability)
    {
        ArgumentNullException.ThrowIfNull(compilation);
        return new MetadataDefinitionSourceResolver(
            new MetadataAssemblyResolver(compilation.MetadataAssemblies, compilation.ReferenceAssemblyAliases, availability), compilation.OlderSources);
    }
}
