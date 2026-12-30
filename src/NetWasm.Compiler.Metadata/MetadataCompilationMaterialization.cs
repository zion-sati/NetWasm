// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

public sealed record MetadataCompilationMaterialization(
    ImmutableArray<ManagedAssembly> Assemblies,
    DefinitionTable<TypeDefinitionModel> Types,
    DefinitionTable<FieldDefinitionModel> Fields,
    DefinitionTable<MethodDefinitionModel> Methods,
    ImmutableDictionary<string, MetadataAssemblySnapshot> MetadataAssemblies,
    ImmutableDictionary<string, string> ReferenceAssemblyAliases)
{
    internal ImmutableDictionary<(AssemblyIdentity Assembly, string FullName), OriginalContractType> OriginalContractTypes { get; init; } =
        ImmutableDictionary<(AssemblyIdentity, string), OriginalContractType>.Empty;

    public DefinitionTable<PropertyDefinitionModel> Properties { get; init; } =
        DefinitionTable<PropertyDefinitionModel>.Empty;

    // The older file of each definition that is not in its assembly any more (RemainingDefinitions).
    internal FrozenDictionary<EntityKey, MetadataAssemblySnapshot> OlderSources { get; init; } = FrozenDictionary<EntityKey, MetadataAssemblySnapshot>.Empty;

    // Types by assembly and full name, and by full name alone: built once per compile for
    // every resolver and finder.
    public TypeNameTable TypesByName { get; init; } = TypeNameTable.Empty;
    public TypeNamesakeTable TypesByFullName { get; init; } = TypeNamesakeTable.Empty;

    // Every assembly's types, in the assemblies' order.
    public ImmutableArray<TypeDefinitionModel> AllTypes { get; init; } = [];
}
