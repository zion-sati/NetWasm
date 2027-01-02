// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// Lays the types out with a full compile's own builder. It starts from the layouts of their base types the program has, so
/// that it gives a number to nothing but the types themselves.
/// </summary>
internal sealed class AddedTypeLayouter(
    IValueLayoutResolverFactory values,
    IManagedObjectLayoutBuilderFactory objects,
    ITypeFinderFactory finders,
    ITypeIdentityResolverFactory identities,
    IMetadataEntityBaseTypeResolverFactory entityBases,
    IMetadataIdentityBaseTypeResolverFactory identityBases,
    ILayoutBaseTypeResolverFactory layoutBases) : IAddedTypeLayouter
{
    private readonly IValueLayoutResolverFactory _values = values ?? throw new ArgumentNullException(nameof(values));
    private readonly IManagedObjectLayoutBuilderFactory _objects = objects ?? throw new ArgumentNullException(nameof(objects));
    private readonly ITypeFinderFactory _finders = finders ?? throw new ArgumentNullException(nameof(finders));
    private readonly ITypeIdentityResolverFactory _identities = identities ?? throw new ArgumentNullException(nameof(identities));
    private readonly IMetadataEntityBaseTypeResolverFactory _entityBases = entityBases ?? throw new ArgumentNullException(nameof(entityBases));
    private readonly IMetadataIdentityBaseTypeResolverFactory _identityBases = identityBases ?? throw new ArgumentNullException(nameof(identityBases));
    private readonly ILayoutBaseTypeResolverFactory _layoutBases = layoutBases ?? throw new ArgumentNullException(nameof(layoutBases));

    public CutoffFinding<AddedTypeLayouts> Layout(ImmutableArray<CliTypeIdentity> types, int firstTypeId, WasmTarget target, UnitAnswers last,
        MetadataCompilationSnapshot snapshot, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(last);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(metadata);
        var (identities, bases) = (_identities.Create(snapshot), _layoutBases.Create(snapshot));
        var laidOut = new ManagedValueLayoutState();
        var state = new ManagedTypeLayoutBuildState(laidOut) { NextTypeId = firstTypeId };
        foreach (var known in types.Select(bases.Resolve).OfType<CliTypeIdentity>().Except(types))
        {
            var instantiated = known.Shape == CliTypeShape.GenericInstantiation;
            var definition = metadata.TypeDefinitions.ResolveTypeIdentity(known).Key;
            var (kind, key) = instantiated ? (UnitQueryKind.ObjectLayout, known.CanonicalName) : (UnitQueryKind.ObjectLayoutOfDefinition, UnitQueryKeys.Of(definition));
            if (!last.Holds(kind, key)) return Blocked($"the program does not have {known}, the base of an added type");
            var layout = last.Get<ObjectLayout>(kind, key);
            if (instantiated)
            {
                state.ConstructedObjects.Add(known, layout);
                continue;
            }

            state.Objects.Add(definition, layout);
            state.ObjectIdentities.Add(known, layout);
        }
        var layoutTarget = WasmTargetLayout.For(target);
        var values = _values.Create(metadata.TypeDefinitions, metadata.Fields, layoutTarget, laidOut);
        var builder = _objects.Create(metadata.Types, metadata.Fields, _finders.Create(snapshot), metadata.TypeDefinitions, identities, _entityBases.Create(snapshot),
            _identityBases.Create(snapshot), layoutTarget, state, values);
        var added = types.Select(identity =>
        {
            // An array is described by System.Array.
            var isArray = identity.Shape is CliTypeShape.SzArray or CliTypeShape.Array;
            var definition = metadata.TypeDefinitions.ResolveTypeIdentity(isArray ? bases.Resolve(identity)! : identity);
            var layout = Alone(identity.Shape == CliTypeShape.Named ? builder.Build(definition.Key) : builder.Build(identity));
            // A static field or a local may hold it.
            values.Resolve(identity);
            return new AddedType(definition, identity, state.BaseTypeIds.GetValueOrDefault(layout.TypeId.Value), layout)
            {
                DeclaringType = definition.DeclaringType is { } outer ? identities.GetTypeIdentity(outer) : null,
                Value = definition.IsValueType ? Boxed(laidOut.Values[identity], layoutTarget) : null,
            };
        }).ToImmutableArray();
        // One more number than types is a type nobody asked for, such as a base of a base.
        if (state.NextTypeId != firstTypeId + types.Length) return Blocked("an added type needs another the program does not have");
        var own = added.SelectMany(static type => type.Definition.Fields).ToHashSet();
        return new AddedTypeLayouts(added,
            [.. laidOut.Fields.Where(field => own.Contains(field.Key) || !last.Holds(UnitQueryKind.InstanceFieldOfDefinition, UnitQueryKeys.Of(field.Key))).Select(static field => (field.Key, field.Value))],
            [.. laidOut.ConstructedFields.Select(static field => (field.Key, field.Value))],
            [.. laidOut.Values.Values.Where(value => !last.Holds(UnitQueryKind.ValueLayout, value.Type.CanonicalName))]);
    }

    // As AppendingTypeIdNumberer numbers it: no other type is within its range.
    private static ObjectLayout Alone(ObjectLayout layout) => layout with { LastSubtypeId = new(ProgramNumberKind.LastSubtype, layout.TypeId.Value) };

    private static RuntimeValueLayout Boxed(ValueLayout value, WasmTargetLayout target) =>
        new(value.Size, ManagedTypeLayoutCompiler.Align(target.ObjectHeaderSize, value.Alignment), value.ReferenceOffsets);

    private static CutoffFinding<AddedTypeLayouts> Blocked(string obstacle) => CutoffFinding<AddedTypeLayouts>.Blocked(obstacle);
}
