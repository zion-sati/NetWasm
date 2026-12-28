// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// A method that asks a type known only as the program runs for an attribute has a case for each type that carries it, in code
/// that only a whole compile writes. The attributes asked for are held with the plans (UnitProgramFacts.AskedAttributes).
/// </summary>
internal sealed class AskedAttributeObstacleFinder(
    IDeclaredAttributeTypeReader declared,
    IRemovedTypeFinderFactory removed,
    IAttributeTypeFilterFactory filters,
    ITypeIdentityResolverFactory identities) : IAddedTypeObstacleFinder
{
    private readonly IDeclaredAttributeTypeReader _declared = declared ?? throw new ArgumentNullException(nameof(declared));
    private readonly IRemovedTypeFinderFactory _removed = removed ?? throw new ArgumentNullException(nameof(removed));
    private readonly IAttributeTypeFilterFactory _filters = filters ?? throw new ArgumentNullException(nameof(filters));
    private readonly ITypeIdentityResolverFactory _identities = identities ?? throw new ArgumentNullException(nameof(identities));

    public string? Find(TypeDefinitionModel type, KeptCompilation kept, EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        var asked = kept.Plans.Program.AskedAttributes;
        if (asked.IsEmpty) return null;
        var gone = _removed.Create(request);
        if (asked.Select(gone.Find).FirstOrDefault(static found => found is not null) is { } missing) return $"{missing} is gone";
        var filter = _filters.Create(request.Metadata, metadata);
        var identity = _identities.Create(request.Metadata).GetTypeIdentity(type.Key);
        return _declared.Read(identity, request.Metadata, metadata).FirstOrDefault(attribute => asked.Any(wanted => filter.Matches(attribute, wanted))) is { } found
            ? $"{identity} is new and has {found}, which the program asks its types for"
            : null;
    }
}
