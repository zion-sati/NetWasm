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

internal sealed class AddedTypeReader(ITypeIdentityResolverFactory identities, IMetadataIdentityBaseTypeResolverFactory bases,
    IRuntimeTypeTableFactReader facts, IRuntimeTypeFactsClosurePlannerFactory closures, IProgramItemHasher hasher) : IAddedTypeReader
{
    private readonly ITypeIdentityResolverFactory _identities = identities ?? throw new ArgumentNullException(nameof(identities));
    private readonly IMetadataIdentityBaseTypeResolverFactory _bases = bases ?? throw new ArgumentNullException(nameof(bases));
    private readonly IRuntimeTypeTableFactReader _facts = facts ?? throw new ArgumentNullException(nameof(facts));
    private readonly IRuntimeTypeFactsClosurePlannerFactory _closures = closures ?? throw new ArgumentNullException(nameof(closures));
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

    public ImmutableArray<CliTypeIdentity> Read(IEnumerable<ReachableMethodAnalysis> methods, ProgramNumbers numbers, EarlyCutoffRequest request,
        ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(numbers);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        var (identities, bases) = (_identities.Create(request.Metadata), _bases.Create(request.Metadata));
        ImmutableArray<CliTypeIdentity> named = [.. methods.SelectMany(method => Named(method.Instructions)).Distinct().Where(IsMissing)];
        if (named.IsEmpty) return named;
        var facts = _facts.Read(request.Inputs.Previous.Items);
        ImmutableArray<CliTypeIdentity> joined = facts.Types ? _closures.Create(request.Metadata, metadata.TypeDefinitions).Plan(named, facts.Reads) : [];
        return [.. named.Concat(joined.Where(IsMissing)).Distinct()
            .OrderBy(static type => type.Shape != CliTypeShape.Named).ThenBy(static type => type.Assembly?.Name, StringComparer.Ordinal)
            .ThenBy(Token).ThenBy(static type => type.CanonicalName, StringComparer.Ordinal)
            .SelectMany(WithBases).Distinct()];

        // A generic definition has no objects and no values.
        IEnumerable<CliTypeIdentity> Named(ReachabilityInstructionAnalysis facts) => facts.Types.Select(identities.GetTypeIdentity)
            .Concat(facts.ConstructedTypes).Concat(facts.AllocatedTypes).Concat(facts.RuntimeTypes).Concat(Used(facts))
            .Where(type => type.Shape == CliTypeShape.GenericInstantiation && !type.ContainsGenericParameters ||
                type.Shape == CliTypeShape.Named && metadata.TypeDefinitions.ResolveTypeIdentity(type).GenericArity == 0);

        // Code that makes a value of a struct by its constructor, and calls it, names only the fields.
        IEnumerable<CliTypeIdentity> Used(ReachabilityInstructionAnalysis facts) => facts.Entities
            .Where(static entity => entity.Operation is CilOperation.LoadField or CilOperation.LoadFieldAddress or CilOperation.StoreField)
            .Where(entity => !request.Inputs.Previous.Items.Contains(_hasher.Hash(ProgramItemKinds.NamedEntities, ProgramItemNames.Of(entity))))
            .Select(entity => identities.GetTypeIdentity(metadata.Fields.GetField(entity.Entity).DeclaringType))
            .Concat(facts.Fields.Where(field => !field.Definition.IsStatic && !request.Inputs.Previous.Items.Contains(_hasher.Hash(ProgramItemKinds.Fields, field.CanonicalName)))
                .Select(static field => field.DeclaringType))
            .Where(static type => type.IsValueType);

        bool IsMissing(CliTypeIdentity type) => !numbers.Types.ContainsKey(type.CanonicalName);

        int Token(CliTypeIdentity type) => type.Shape == CliTypeShape.Named ? metadata.TypeDefinitions.ResolveTypeIdentity(type).Key.MetadataToken : 0;

        IEnumerable<CliTypeIdentity> WithBases(CliTypeIdentity type) =>
            type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation && bases.GetBaseType(type) is { } parent && IsMissing(parent)
                ? WithBases(parent).Append(type)
                : [type];
    }
}
