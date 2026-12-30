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

    public CutoffFinding<AddedTypeRelations> Read(ImmutableArray<AddedType> types, KeptCompilation kept, EarlyCutoffRequest request,
        ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        var (numbers, bases, interfaces) = (kept.Plans.Numbers.Types, _baseTypes.Create(request.Metadata), _interfaces.Create(request.Metadata));
        var declared = types.Select(type => Declared(type.Identity, bases, interfaces)).ToArray();
        // What a type of the program or of the edit may convert to now.
        var targets = types.Where(static type => type.Definition.IsInterface || type.Definition.GenericParameterVariances.Any(static variance => variance != CliGenericVariance.Invariant))
            .ToDictionary(static type => type.Identity, static type => type.Layout.TypeId.Value);
        // One of a type that implements nothing is found by no interface.
        if (targets.Count == 0 && declared.All(static type => type.Count == 0)) return new AddedTypeRelations(types, ImmutableDictionary<int, ImmutableArray<int>>.Empty);
        var registered = new Dictionary<CliTypeIdentity, int>(targets);
        var listed = _facts.Read(request.Inputs.Previous.Items).Reads.Interfaces;
        if (listed && declared.SelectMany(static type => type).FirstOrDefault(type => !numbers.ContainsKey(type.CanonicalName) && !targets.ContainsKey(type)) is { } unknown)
            return Blocked($"the program can list a type's interfaces and does not have {unknown}");
        var gone = _removed.Create(request);
        // Those of the last full compile, and what edits added since.
        foreach (var type in kept.Plans.Program.VariantInterfaces.Concat(kept.Plans.Program.AppendedTypes.Where(static type => type.Shape == CliTypeShape.GenericInstantiation)))
        {
            if (gone.Find(type) is { } missing) return Blocked($"{missing} is gone");
            registered.Add(type, numbers[type.CanonicalName].TypeId);
        }
        foreach (var type in declared.SelectMany(static type => type))
        {
            if (numbers.TryGetValue(type.CanonicalName, out var number)) registered.TryAdd(type, number.TypeId);
        }
        // Only an added type that others convert to has the program's types gone through.
        Dictionary<int, ImmutableArray<int>>? converted = [];
        if (targets.Count != 0 && !Converted(kept.Plans, gone, Builder(targets)).Holds(out converted, out var unread)) return Blocked(unread);
        var builder = Builder(registered);
        return new AddedTypeRelations([.. types.Select((type, index) => type with
        {
            AssignableTypeIds = builder.Build(type.Identity),
            ImplementedInterfaceTypeIds = listed ? [.. declared[index].Select(type => registered[type]).Order()] : [],
        })], converted);

        IAssignableTypeMetadataBuilder Builder(Dictionary<CliTypeIdentity, int> to) => _assignableTypes.Create(request.Metadata, _finders.Create(request.Metadata),
            metadata.TypeDefinitions, _identities.Create(request.Metadata), bases, to.Select(static type => (type.Key, type.Value)));
    }

    // An object of the program may be used as an added type: by variance, or because no code of the program named that interface of its.
    private static CutoffFinding<Dictionary<int, ImmutableArray<int>>> Converted(UnitPlans plans, IRemovedTypeFinder gone, IAssignableTypeMetadataBuilder targets)
    {
        var converted = new Dictionary<int, ImmutableArray<int>>();
        foreach (var type in plans.Program.RuntimeTypes.Concat(plans.Program.AllocatedTypes).Distinct())
        {
            if (gone.Find(type) is { } missing)
            {
                // The class of a lambda that is gone, of which no file is kept, implements nothing.
                if (type.Shape == CliTypeShape.Named) continue;
                return CutoffFinding<Dictionary<int, ImmutableArray<int>>>.Blocked($"{missing} is gone");
            }

            if (targets.Build(type) is { IsEmpty: false } added && plans.Numbers.Types.TryGetValue(type.CanonicalName, out var number)) converted.Add(number.TypeId, added);
        }

        return converted;
    }

    private static HashSet<CliTypeIdentity> Declared(CliTypeIdentity type, IMetadataIdentityBaseTypeResolver bases, IImplementedInterfaceResolver interfaces)
    {
        var found = new HashSet<CliTypeIdentity>();
        for (var current = type; current is not null; current = bases.GetBaseType(current)) found.UnionWith(interfaces.GetInterfaces(current));
        return found;
    }

    private static CutoffFinding<AddedTypeRelations> Blocked(string obstacle) => CutoffFinding<AddedTypeRelations>.Blocked(obstacle);
}
