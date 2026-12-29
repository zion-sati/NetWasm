// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.CompilerServices;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

public sealed class MetadataCompilationMaterializationFactory :
    IMetadataCompilationMaterializationFactory
{
    private readonly ConditionalWeakTable<MetadataCompilationSnapshot,
        MetadataCompilationMaterialization> _materializations = new();

    public MetadataCompilationMaterialization Create(MetadataCompilationSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return _materializations.GetValue(snapshot, static current => Materialize(current));
    }

    private static MetadataCompilationMaterialization Materialize(
        MetadataCompilationSnapshot snapshot)
    {
        var metadataAssemblies = snapshot.Assemblies.ToImmutableDictionary(
            assembly => assembly.Identity.Name,
            assembly => assembly.Metadata,
            StringComparer.Ordinal);
        return new MetadataCompilationMaterialization(
            snapshot.Assemblies,
            DefinitionTable<TypeDefinitionModel>.Of(snapshot.Types, type => type.Key),
            DefinitionTable<FieldDefinitionModel>.Of(snapshot.Assemblies.SelectMany(assembly => assembly.Fields.Values), field => field.Key),
            DefinitionTable<MethodDefinitionModel>.Of(snapshot.Methods, method => method.Key),
            metadataAssemblies,
            snapshot.ReferenceAssemblyAliases ?? ImmutableDictionary<string, string>.Empty)
        {
            OriginalContractTypes = OriginalContractType.Index(snapshot),
            Properties = DefinitionTable<PropertyDefinitionModel>.Of(
                snapshot.Assemblies.SelectMany(assembly => assembly.Properties.Values),
                property => property.Key),
            TypesByName = TypeNameTable.Of(snapshot.Types),
            TypesByFullName = TypeNamesakeTable.Of(snapshot.Types, metadataAssemblies),
            AllTypes = snapshot.Types,
        };
    }
}
