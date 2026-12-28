// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class AddedTypeReader(ITypeIdentityResolverFactory identities, IMetadataEntityBaseTypeResolverFactory bases) : IAddedTypeReader
{
    private readonly ITypeIdentityResolverFactory _identities = identities ?? throw new ArgumentNullException(nameof(identities));
    private readonly IMetadataEntityBaseTypeResolverFactory _bases = bases ?? throw new ArgumentNullException(nameof(bases));

    public ImmutableArray<EntityKey> Read(IEnumerable<ReachableMethodAnalysis> methods, ProgramNumbers numbers, MetadataCompilationSnapshot snapshot,
        ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(numbers);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(metadata);
        var (identities, bases) = (_identities.Create(snapshot), _bases.Create(snapshot));
        return [.. methods.SelectMany(method => Named(method.Instructions, metadata)).Distinct().Where(IsMissing)
            .OrderBy(static type => type.Assembly.Name, StringComparer.Ordinal).ThenBy(static type => type.MetadataToken)
            .SelectMany(WithBases).Distinct()];

        bool IsMissing(EntityKey type) => metadata.Types.GetTypeDefinition(type).GenericArity == 0 &&
            !numbers.Types.ContainsKey(identities.GetTypeIdentity(type).CanonicalName);

        IEnumerable<EntityKey> WithBases(EntityKey type) => bases.GetBaseType(type) is { } parent && IsMissing(parent) ? WithBases(parent).Append(type) : [type];
    }

    // An instantiation, an array or a pointer is no definition: the items of the methods that name one say whether the program has
    // it, and so they do for a generic type.
    private static IEnumerable<EntityKey> Named(ReachabilityInstructionAnalysis facts, ProgramMetadataServices metadata) =>
        facts.Types.Concat(facts.ConstructedTypes.Concat(facts.AllocatedTypes).Concat(facts.RuntimeTypes)
            .Where(static type => type.Shape == CliTypeShape.Named).Select(type => metadata.TypeDefinitions.ResolveTypeIdentity(type).Key));
}
