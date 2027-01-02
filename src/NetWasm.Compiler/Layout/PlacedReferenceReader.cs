// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Layout;

// ECMA-335 II.10.7 lets one object reference completely overlap another, whichever structs the two are in. Bodies are
// summarized side by side, so each answer resolves its layouts in a state of its own.
internal sealed class PlacedReferenceReader(
    ITypeDefinitionResolver types,
    IFieldRepository fields,
    IValueLayoutResolverFactory layouts,
    WasmTargetLayout target) : IPlacedReferenceReader
{
    private readonly ITypeDefinitionResolver _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IValueLayoutResolverFactory _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly WasmTargetLayout _target = target ?? throw new ArgumentNullException(nameof(target));
    private readonly ConcurrentDictionary<CliTypeIdentity, ImmutableArray<SharedReferenceAddress>> _known = [];

    public ImmutableArray<SharedReferenceAddress> Read(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return _known.GetOrAdd(type, static (type, reader) => reader.Place(type), this);
    }

    private ImmutableArray<SharedReferenceAddress> Place(CliTypeIdentity type)
    {
        var definition = _types.ResolveTypeIdentity(type);
        if (definition.LayoutKind != CliTypeLayoutKind.Explicit) return [];
        var state = new ManagedValueLayoutState();
        var structs = _layouts.Create(_types, _fields, _target, state);
        return [.. InstanceFields(definition)
            .SelectMany(field => References(field, type, new(null, field.ExplicitOffset.GetValueOrDefault()), structs, state))
            .Distinct()
            .GroupBy(static placed => placed.Address, static placed => placed.Reference)
            .Select(static address => address.ToImmutableArray())
            .Where(static references => references.Length > 1)
            .Select(static references => new SharedReferenceAddress(references,
                references.All(reference => reference.Type.Equals(references[0].Type)) ? references[0].Type : null))];
    }

    // The references a field at the address holds: itself, or those of its struct at the offsets of the struct's layout. Two
    // ref fields at one address point to one location, so what they point to shares its addresses.
    private IEnumerable<(PlacedAddress Address, PlacedReference Reference)> References(FieldDefinitionModel field,
        CliTypeIdentity declaringType, PlacedAddress address, IValueLayoutResolver structs, ManagedValueLayoutState state)
    {
        var type = Instance(field, declaringType).FieldType.Unmodified();
        if (type.Shape == CliTypeShape.ManagedByReference && address.Through is null)
        {
            type = type.ElementType!.Unmodified();
            address = new(address.Offset, 0);
        }
        if (type.StackKind == CliValueKind.ManagedReference) return [(address, new(field, declaringType, type))];
        if (type.StackKind != CliValueKind.ValueType || !structs.Resolve(type).ContainsReferences) return [];
        var definition = _types.ResolveTypeIdentity(type);
        // An inline array repeats its one field.
        return InstanceFields(definition).SelectMany(inner => Enumerable.Range(0, Math.Max(1, definition.InlineArrayLength))
            .SelectMany(index => References(inner, type, address with { Offset = address.Offset + At(inner, type, index, state) }, structs, state)));
    }

    // An offset in the type, or in what the type's ref field at Through points to.
    private readonly record struct PlacedAddress(int? Through, int Offset);

    private static int At(FieldDefinitionModel field, CliTypeIdentity declaringType, int index, ManagedValueLayoutState state)
    {
        var instance = Instance(field, declaringType);
        var layout = instance.IsConstructed ? state.ConstructedFields[instance.CanonicalName] : state.Fields[field.Key];
        return layout.Offset + index * layout.Size;
    }

    private static FieldInstanceModel Instance(FieldDefinitionModel field, CliTypeIdentity declaringType) =>
        new(field, declaringType, declaringType.Shape == CliTypeShape.GenericInstantiation
            ? field.SignatureType.Substitute(declaringType.TypeArguments)
            : field.SignatureType);

    private IEnumerable<FieldDefinitionModel> InstanceFields(TypeDefinitionModel definition) =>
        definition.Fields.Select(_fields.GetField).Where(static field => !field.IsStatic);
}
