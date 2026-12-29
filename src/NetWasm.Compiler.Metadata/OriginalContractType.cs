// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

internal sealed record OriginalContractType(
    MetadataAssemblySnapshot Source,
    TypeDefinitionModel Definition)
{
    public static ImmutableDictionary<(AssemblyIdentity Assembly, string FullName), OriginalContractType> Index(MetadataCompilationSnapshot snapshot) =>
        snapshot.OriginalContractAssemblies
            .SelectMany(static assembly => assembly.Types.Values.Select(type => new OriginalContractType(assembly.Metadata, type)))
            .ToImmutableDictionary(static contract => (contract.Source.Identity, contract.Definition.FullName));
}
