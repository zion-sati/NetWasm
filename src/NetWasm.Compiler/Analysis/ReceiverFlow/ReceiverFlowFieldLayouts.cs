// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// The reference fields an object or value of a type holds, as the flow's field nodes: what a view of the object as
// another type, or an address offset from one of its fields, may read or write (RECEIVER_TYPE_FLOW_DESIGN.md, 11.3).
internal interface IReceiverFlowFieldLayouts
{
    // The type's own and its base types' instance fields of reference type, and those of its value-type fields,
    // recursively; with statics, its own static fields instead (a static field's neighbors). Each with its type.
    ImmutableArray<(FlowNodeKey Node, CliTypeIdentity Type)> ReferenceFields(CliTypeIdentity type, bool statics = false);
}

// The base types a view of an object as a class may also read the fields of (RECEIVER_TYPE_FLOW_DESIGN.md, 11.3).
internal interface IReceiverFlowBaseTypes
{
    // The type's base types, nearest first: a class's or struct's, an array's (System.Array and object).
    ImmutableArray<CliTypeIdentity> BaseTypes(CliTypeIdentity type);
}

internal static class ReceiverFlowFieldKeys
{
    // A field's node: one per field definition, and one per instantiation of a generic type's field.
    internal static FlowNodeKey Of(EntityKey field, CliTypeIdentity? declaringType) =>
        new(FlowNodeKind.Field, declaringType is { Shape: CliTypeShape.GenericInstantiation }
            ? $"{field}|{declaringType.CanonicalName}"
            : field.ToString());
}

internal sealed class ReceiverFlowFieldLayouts(
    ITypeDefinitionResolver typeDefinitions,
    IFieldRepository fields,
    IReceiverFlowBaseTypes baseTypes) : IReceiverFlowFieldLayouts
{
    private readonly ITypeDefinitionResolver _typeDefinitions =
        typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IReceiverFlowBaseTypes _baseTypes = baseTypes ?? throw new ArgumentNullException(nameof(baseTypes));
    private readonly Dictionary<(CliTypeIdentity, bool), ImmutableArray<(FlowNodeKey, CliTypeIdentity)>> _referenceFields = [];
    // Layouts being listed: one that reaches itself adds nothing more.
    private readonly HashSet<(CliTypeIdentity, bool)> _listing = [];

    public ImmutableArray<(FlowNodeKey Node, CliTypeIdentity Type)> ReferenceFields(CliTypeIdentity type, bool statics = false)
    {
        ArgumentNullException.ThrowIfNull(type);
        type = Unmodified(type);
        if (_referenceFields.TryGetValue((type, statics), out var known)) return known;
        if (!ReceiverFlowCompositeTypes.Contains(type, _typeDefinitions) || !_listing.Add((type, statics))) return [];
        var found = ImmutableArray.CreateBuilder<(FlowNodeKey, CliTypeIdentity)>();
        foreach (var owner in statics ? [type] : (ImmutableArray<CliTypeIdentity>)[type, .. _baseTypes.BaseTypes(type)])
        {
            var arguments = owner.Shape == CliTypeShape.GenericInstantiation ? owner.TypeArguments : [];
            foreach (var key in _typeDefinitions.ResolveTypeIdentity(owner).Fields)
            {
                var field = _fields.GetField(key);
                if (field.IsLiteral || field.IsStatic != statics) continue;
                var fieldType = Unmodified(arguments.IsEmpty ? field.SignatureType : field.SignatureType.Substitute(arguments));
                if (fieldType.StackKind == CliValueKind.ManagedReference) found.Add((ReceiverFlowFieldKeys.Of(key, owner), fieldType));
                else if (fieldType.IsValueType) found.AddRange(ReferenceFields(fieldType));
            }
        }
        _listing.Remove((type, statics));
        var result = found.ToImmutable();
        _referenceFields[(type, statics)] = result;
        return result;
    }

    private static CliTypeIdentity Unmodified(CliTypeIdentity type)
    {
        while (type.Shape == CliTypeShape.Modified) type = type.ElementType!;
        return type;
    }
}

internal sealed class ReceiverFlowBaseTypes(
    ITypeDefinitionResolver typeDefinitions,
    IBaseTypeResolver baseTypes) : IReceiverFlowBaseTypes
{
    private readonly ITypeDefinitionResolver _typeDefinitions =
        typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IBaseTypeResolver _baseTypes = baseTypes ?? throw new ArgumentNullException(nameof(baseTypes));
    private readonly Dictionary<CliTypeIdentity, ImmutableArray<CliTypeIdentity>> _bases = [];

    public ImmutableArray<CliTypeIdentity> BaseTypes(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (_bases.TryGetValue(type, out var known)) return known;
        var found = ImmutableArray.CreateBuilder<CliTypeIdentity>();
        var start = ReceiverFlowCompositeTypes.Contains(type, _typeDefinitions) ||
            type.Shape is CliTypeShape.SzArray or CliTypeShape.Array
                ? _baseTypes.Resolve(type)
                : null;
        for (var current = start; current is not null; current = _baseTypes.Resolve(current))
            found.Add(current);
        var result = found.ToImmutable();
        _bases[type] = result;
        return result;
    }
}

internal static class ReceiverFlowCompositeTypes
{
    // A class or struct, which has fields of its own: not a primitive, array, pointer, interface or generic parameter.
    internal static bool Contains(CliTypeIdentity type, ITypeDefinitionResolver typeDefinitions) =>
        type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation && !type.ContainsGenericParameters &&
        !typeDefinitions.ResolveTypeIdentity(type).IsInterface;
}
