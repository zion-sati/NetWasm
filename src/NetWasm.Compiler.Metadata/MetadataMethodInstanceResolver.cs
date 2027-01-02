// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

internal sealed class MetadataMethodInstanceResolver(
    IMetadataDefinitionSourceResolver sources,
    IMetadataMethodReferenceResolver references) : IMethodInstanceResolver
{
    public MethodInstanceModel ResolveMethodInstance(
        AssemblyIdentity source,
        int metadataToken,
        string methodDisplayName,
        int ilOffset,
        CliGenericContext? genericContext = null) =>
        references.Resolve(
            sources.Resolve(new(source, metadataToken)),
            metadataToken,
            methodDisplayName,
            ilOffset,
            genericContext);
}
