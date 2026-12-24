// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

internal sealed class MetadataTypeFinder : ITypeFinder
{
    private readonly FrozenDictionary<string, ImmutableArray<TypeDefinitionModel>>
        _typesByFullName;
    private readonly IMetadataAvailabilityValidator _availability;
    private readonly ITypeNamesakeResolver _namesakes;

    public MetadataTypeFinder(
        ImmutableArray<TypeDefinitionModel> types,
        IMetadataAvailabilityValidator availability,
        ITypeNamesakeResolver namesakes,
        IReadOnlyDictionary<string, MetadataAssemblySnapshot>? assemblies = null)
        : this(Index(types, assemblies), availability, namesakes)
    {
    }

    public MetadataTypeFinder(
        FrozenDictionary<string, ImmutableArray<TypeDefinitionModel>> typesByFullName,
        IMetadataAvailabilityValidator availability,
        ITypeNamesakeResolver namesakes)
    {
        _typesByFullName = typesByFullName;
        _availability = availability;
        _namesakes = namesakes ?? throw new ArgumentNullException(nameof(namesakes));
    }

    // Types by full name, in their given order. With the assemblies, a type that an alias
    // places in another assembly is found there only, not also under the alias.
    internal static FrozenDictionary<string, ImmutableArray<TypeDefinitionModel>> Index(
        IEnumerable<TypeDefinitionModel> types,
        IReadOnlyDictionary<string, MetadataAssemblySnapshot>? assemblies = null) => types
        .Where(type => assemblies is null ||
            !assemblies.TryGetValue(type.Key.Assembly.Name, out var source) ||
            source.AssemblyIdentityAliases.Canonicalize(type.Key.Assembly, type.FullName) == type.Key.Assembly)
        .GroupBy(type => type.FullName, StringComparer.Ordinal)
        .ToFrozenDictionary(
            group => group.Key,
            group => group.ToImmutableArray(),
            StringComparer.Ordinal);

    public TypeDefinitionModel FindType(string fullName, string feature)
    {
        _availability.Validate();
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        ArgumentException.ThrowIfNullOrWhiteSpace(feature);
        if (_typesByFullName.TryGetValue(fullName, out var matches) &&
            _namesakes.Resolve(matches.AsSpan(), CoreLibrary.Name) is { } match)
        {
            return match;
        }

        // A name with namesakes fails in the resolver, which names their assemblies, unless CoreLib's may be taken.
        throw new CompilerException(new CompilerDiagnostic(
            DiagnosticCode.AssemblyResolution, $"type '{fullName}' was not found: it is needed for {feature}"));
    }
}
