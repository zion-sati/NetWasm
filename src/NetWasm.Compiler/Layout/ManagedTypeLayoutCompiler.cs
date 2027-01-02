// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Layout;

internal sealed class ManagedTypeLayoutCompiler : IManagedTypeLayoutCompiler
{
    private readonly ManagedTypeLayoutBuildState _state;
    private readonly WasmTargetLayout _target;
    private readonly IReachableObjectLayoutBuilder _reachableObjects;
    private readonly IStaticFieldValueLayoutResolver _staticFieldValues;
    private readonly IMethodValueLayoutResolver _methodValues;
    private readonly IImplicitObjectLayoutBuilder _implicitObjects;
    private readonly IValueTypeLayoutResolver _valueTypes;
    private readonly IRemovedObjectLayoutBuilder _removedObjects;
    private readonly IDelegateFieldOffsetResolver _delegateOffsets;
    private readonly ITypeIdNumberer _typeIds;

    internal ManagedTypeLayoutCompiler(
        ManagedTypeLayoutBuildState state,
        WasmTargetLayout target,
        IReachableObjectLayoutBuilder reachableObjects,
        IStaticFieldValueLayoutResolver staticFieldValues,
        IMethodValueLayoutResolver methodValues,
        IImplicitObjectLayoutBuilder implicitObjects,
        IValueTypeLayoutResolver valueTypes,
        IRemovedObjectLayoutBuilder removedObjects,
        IDelegateFieldOffsetResolver delegateOffsets,
        ITypeIdNumberer typeIds)
    {
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _target = target ?? throw new ArgumentNullException(nameof(target));
        _reachableObjects = reachableObjects ??
            throw new ArgumentNullException(nameof(reachableObjects));
        _staticFieldValues = staticFieldValues ??
            throw new ArgumentNullException(nameof(staticFieldValues));
        _methodValues = methodValues ??
            throw new ArgumentNullException(nameof(methodValues));
        _implicitObjects = implicitObjects ??
            throw new ArgumentNullException(nameof(implicitObjects));
        _valueTypes = valueTypes ?? throw new ArgumentNullException(nameof(valueTypes));
        _removedObjects = removedObjects ?? throw new ArgumentNullException(nameof(removedObjects));
        _delegateOffsets = delegateOffsets ??
            throw new ArgumentNullException(nameof(delegateOffsets));
        _typeIds = typeIds ?? throw new ArgumentNullException(nameof(typeIds));
    }

    public ManagedTypeLayouts Compile()
    {
        _reachableObjects.Build();
        // Before the locals its fields may have become: a failure names the object's field, as where the object stays.
        _removedObjects.Build();
        _staticFieldValues.Resolve();
        _methodValues.Resolve();
        _implicitObjects.Build();
        _valueTypes.Resolve();
        var offsets = _delegateOffsets.Resolve();
        NumberTypes();
        return new ManagedTypeLayouts(
            _state.Objects.ToImmutableDictionary(),
            _state.ObjectIdentities.ToImmutableDictionary(),
            _state.ObjectsByName.ToImmutableDictionary(StringComparer.Ordinal),
            _state.ConstructedObjects.ToImmutableDictionary(),
            _state.ValueLayouts,
            _target,
            offsets.Target,
            offsets.MethodId,
            offsets.InvocationList,
            offsets.InvocationCount);
    }

    // Every layout exists now and nothing has read an id yet, so the ids the
    // builders handed out in discovery order become the program's numbers.
    private void NumberTypes()
    {
        var numbers = _typeIds.Number([.. _state.ObjectIdentities.Concat(_state.ConstructedObjects)
            .Select(type => new NumberedType(type.Value.TypeId.Value, _state.BaseTypeIds.GetValueOrDefault(type.Value.TypeId.Value), type.Key.CanonicalName))]);
        ObjectLayout Renumber(ObjectLayout layout) =>
            layout with
            {
                TypeId = new(ProgramNumberKind.Type, numbers[layout.TypeId.Value].TypeId),
                LastSubtypeId = new(ProgramNumberKind.LastSubtype, numbers[layout.TypeId.Value].LastSubtypeId),
            };
        RenumberAll(_state.Objects, Renumber);
        RenumberAll(_state.ObjectIdentities, Renumber);
        RenumberAll(_state.ObjectsByName, Renumber);
        RenumberAll(_state.ConstructedObjects, Renumber);
        var bases = _state.BaseTypeIds.ToArray();
        _state.BaseTypeIds.Clear();
        foreach (var (typeId, baseTypeId) in bases)
        {
            _state.BaseTypeIds.Add(numbers[typeId].TypeId, baseTypeId == 0 ? 0 : numbers[baseTypeId].TypeId);
        }
    }

    private static void RenumberAll<TKey>(Dictionary<TKey, ObjectLayout> layouts, Func<ObjectLayout, ObjectLayout> renumber)
        where TKey : notnull
    {
        foreach (var key in layouts.Keys.ToArray())
        {
            layouts[key] = renumber(layouts[key]);
        }
    }

    internal static int Align(int value, int alignment) =>
        ManagedObjectLayoutBuilder.Align(value, alignment);
}
