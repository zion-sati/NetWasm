// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Metadata;

internal sealed class MaterializationRenewer : IMaterializationRenewer
{
    // Each lookup compares the names of the assemblies that changed. An edit changes one, and a few more where they show its types.
    private const int MostReplaced = 8;

    public MetadataCompilationMaterialization? Renew(MetadataCompilationMaterialization earlier, MetadataCompilationSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(earlier);
        ArgumentNullException.ThrowIfNull(snapshot);
        var assemblies = snapshot.Assemblies.ToDictionary(static assembly => assembly.Identity.Name, StringComparer.Ordinal);
        // An assembly read once keeps its metadata from one compilation to the next.
        string[] replaced =
        [
            .. earlier.MetadataAssemblies.Where(last => !ReferenceEquals(assemblies.GetValueOrDefault(last.Key)?.Metadata, last.Value)).Select(static last => last.Key),
            .. assemblies.Keys.Where(name => !earlier.MetadataAssemblies.ContainsKey(name)),
        ];
        if (replaced.Length > MostReplaced) return null;
        var gone = earlier.Assemblies.Where(assembly => replaced.Contains(assembly.Identity.Name));
        var now = snapshot.Assemblies.Where(assembly => replaced.Contains(assembly.Identity.Name)).ToArray();
        var types = now.SelectMany(static assembly => assembly.Types.Values).ToArray();
        var metadata = snapshot.Assemblies.ToImmutableDictionary(static assembly => assembly.Identity.Name, static assembly => assembly.Metadata, StringComparer.Ordinal);
        return new(snapshot.Assemblies,
            earlier.Types.With(replaced, types, static type => type.Key),
            earlier.Fields.With(replaced, now.SelectMany(static assembly => assembly.Fields.Values), static field => field.Key),
            earlier.Methods.With(replaced, now.SelectMany(static assembly => assembly.Methods.Values), static method => method.Key),
            metadata,
            snapshot.ReferenceAssemblyAliases ?? ImmutableDictionary<string, string>.Empty)
        {
            OriginalContractTypes = OriginalContractType.Index(snapshot),
            Properties = earlier.Properties.With(replaced, now.SelectMany(static assembly => assembly.Properties.Values), static property => property.Key),
            TypesByName = earlier.TypesByName.With(replaced, types),
            TypesByFullName = earlier.TypesByFullName.With(gone.SelectMany(static assembly => assembly.Types.Values), types, metadata,
                snapshot.Assemblies.Select(static (assembly, index) => (assembly.Identity.Name, index)).ToDictionary(static place => place.Name, static place => place.index, StringComparer.Ordinal)),
            AllTypes = snapshot.Types,
        };
    }
}
