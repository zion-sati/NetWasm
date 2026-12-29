// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

internal sealed class MetadataTypeFinder : ITypeFinder
{
    private readonly TypeNamesakeTable _types;
    private readonly IMetadataAvailabilityValidator _availability;
    private readonly ITypeNamesakeResolver _namesakes;

    public MetadataTypeFinder(
        ImmutableArray<TypeDefinitionModel> types,
        IMetadataAvailabilityValidator availability,
        ITypeNamesakeResolver namesakes,
        IReadOnlyDictionary<string, MetadataAssemblySnapshot>? assemblies = null)
        : this(TypeNamesakeTable.Of(types, assemblies), availability, namesakes)
    {
    }

    public MetadataTypeFinder(
        TypeNamesakeTable types,
        IMetadataAvailabilityValidator availability,
        ITypeNamesakeResolver namesakes)
    {
        _types = types;
        _availability = availability;
        _namesakes = namesakes ?? throw new ArgumentNullException(nameof(namesakes));
    }

    public TypeDefinitionModel FindType(string fullName, string feature)
    {
        _availability.Validate();
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        ArgumentException.ThrowIfNullOrWhiteSpace(feature);
        if (_types.Find(fullName) is { IsEmpty: false } matches && _namesakes.Resolve(matches.AsSpan(), CoreLibrary.Name) is { } match) return match;

        // A name with namesakes fails in the resolver, which names their assemblies, unless CoreLib's may be taken.
        throw new CompilerException(new CompilerDiagnostic(
            DiagnosticCode.AssemblyResolution, $"type '{fullName}' was not found: it is needed for {feature}"));
    }
}
