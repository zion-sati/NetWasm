// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.CallReplacements;

namespace NetWasm.Compiler.Metadata;

public sealed record MetadataCompilationSnapshot(
    ImmutableArray<ManagedAssembly> Assemblies,
    AssemblyIdentity EntryAssemblyIdentity,
    ImmutableArray<TypeDefinitionModel> Types,
    ImmutableArray<MethodDefinitionModel> Methods,
    ImmutableArray<MethodDefinitionModel> EntryAssemblyMethods,
    ImmutableDictionary<string, string>? ReferenceAssemblyAliases = null)
{
    /// <summary>Original declarations, isolated from executable types and methods.</summary>
    public ImmutableArray<ManagedAssembly> OriginalContractAssemblies { get; init; } = [];

    // The calls whose method bodies call another method instead of the one they name (ICallReplacementResolver).
    public ImmutableDictionary<CallReplacementSite, EntityKey> CallReplacements { get; init; } =
        ImmutableDictionary<CallReplacementSite, EntityKey>.Empty;
}
