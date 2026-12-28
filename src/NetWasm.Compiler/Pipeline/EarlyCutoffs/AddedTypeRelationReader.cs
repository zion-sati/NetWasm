// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// Asks a full compile's own builder what each type converts to. The program's interfaces it may answer with are those that the
/// types implement, found by name, and every registered one with variance, which a type may convert to without naming it.
/// </summary>
internal sealed class AddedTypeRelationReader(
    IAssignableTypeMetadataBuilderFactory assignableTypes,
    IImplementedInterfaceResolverFactory interfaces,
    IMetadataIdentityBaseTypeResolverFactory baseTypes,
    ITypeFinderFactory finders,
    ITypeIdentityResolverFactory identities,
    IRemovedTypeFinderFactory removed,
    IRuntimeTypeTableFactReader facts) : IAddedTypeRelationReader
{
    private readonly IAssignableTypeMetadataBuilderFactory _assignableTypes = assignableTypes ?? throw new ArgumentNullException(nameof(assignableTypes));
    private readonly IImplementedInterfaceResolverFactory _interfaces = interfaces ?? throw new ArgumentNullException(nameof(interfaces));
    private readonly IMetadataIdentityBaseTypeResolverFactory _baseTypes = baseTypes ?? throw new ArgumentNullException(nameof(baseTypes));
    private readonly ITypeFinderFactory _finders = finders ?? throw new ArgumentNullException(nameof(finders));
    private readonly ITypeIdentityResolverFactory _identities = identities ?? throw new ArgumentNullException(nameof(identities));
    private readonly IRemovedTypeFinderFactory _removed = removed ?? throw new ArgumentNullException(nameof(removed));
    private readonly IRuntimeTypeTableFactReader _facts = facts ?? throw new ArgumentNullException(nameof(facts));

    public CutoffFinding<AddedType[]> Read(ImmutableArray<AddedType> types, KeptCompilation kept, EarlyCutoffRequest request,
        ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        var (numbers, bases, interfaces) = (kept.Plans.Numbers.Types, _baseTypes.Create(request.Metadata), _interfaces.Create(request.Metadata));
        var declared = types.Select(type => Declared(type.Identity, bases, interfaces)).ToArray();
        // One of a type that implements nothing is found by no interface.
        if (declared.All(static type => type.Count == 0)) return types.ToArray();
        var listed = _facts.Read(request.Inputs.Previous.Items).Interfaces;
        if (listed && declared.SelectMany(static type => type).FirstOrDefault(type => !numbers.ContainsKey(type.CanonicalName)) is { } unknown)
            return Blocked($"the program can list a type's interfaces and does not have {unknown}");
        var gone = _removed.Create(request);
        var registered = new Dictionary<CliTypeIdentity, int>();
        foreach (var type in kept.Plans.Program.VariantInterfaces)
        {
            if (gone.Find(type) is { } missing) return Blocked($"{missing} is gone");
            registered.Add(type, numbers[type.CanonicalName].TypeId);
        }
        foreach (var type in declared.SelectMany(static type => type))
        {
            if (numbers.TryGetValue(type.CanonicalName, out var number)) registered.TryAdd(type, number.TypeId);
        }
        var builder = _assignableTypes.Create(request.Metadata, _finders.Create(request.Metadata), metadata.TypeDefinitions,
            _identities.Create(request.Metadata), bases, registered.Select(static type => (type.Key, type.Value)));
        return types.Select((type, index) => type with
        {
            AssignableTypeIds = builder.Build(type.Identity),
            ImplementedInterfaceTypeIds = listed ? [.. declared[index].Select(type => registered[type]).Order()] : [],
        }).ToArray();
    }

    private static HashSet<CliTypeIdentity> Declared(CliTypeIdentity type, IMetadataIdentityBaseTypeResolver bases, IImplementedInterfaceResolver interfaces)
    {
        var found = new HashSet<CliTypeIdentity>();
        for (var current = type; current is not null; current = bases.GetBaseType(current)) found.UnionWith(interfaces.GetInterfaces(current));
        return found;
    }

    private static CutoffFinding<AddedType[]> Blocked(string obstacle) => CutoffFinding<AddedType[]>.Blocked(obstacle);
}
