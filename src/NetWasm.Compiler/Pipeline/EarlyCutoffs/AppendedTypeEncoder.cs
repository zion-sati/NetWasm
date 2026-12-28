// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class AppendedTypeEncoder : IAppendedTypeEncoder
{
    public ImmutableArray<AppendedType> Encode(AddedTypeLayouts layouts)
    {
        ArgumentNullException.ThrowIfNull(layouts);
        var fields = layouts.Fields.ToLookup(static field => field.Field, static field => field.Layout);
        return [.. layouts.Types.Select((type, position) => Encoded(type,
            // The first type brings the values of them all, since several may hold one.
            [.. Of(type), .. type.Definition.Fields.SelectMany(field => fields[field].Select(layout => AppendedLayout.Of(UnitQueryKind.InstanceFieldOfDefinition, UnitQueryKeys.Of(field), layout))),
                .. position == 0 ? layouts.Values.Select(static value => AppendedLayout.Of(UnitQueryKind.ValueLayout, value.Type.CanonicalName, value)) : []]))];
    }

    private static AppendedType Encoded(AddedType type, ImmutableArray<AppendedLayout> layouts) =>
        new(type.Definition.Key, type.Definition.Namespace, type.Definition.Name, type.Definition.IsValueType, type.Layout.TypeId.Value, layouts) { IsAbstract = type.Definition.IsAbstract };

    private static IEnumerable<AppendedLayout> Of(AddedType type) =>
    [
        AppendedLayout.Of(UnitQueryKind.ObjectLayout, type.Identity.CanonicalName, type.Layout),
        AppendedLayout.Of(UnitQueryKind.ObjectLayoutLookup, type.Identity.CanonicalName, new UnitLookup<ObjectLayout>(true, type.Layout)),
        AppendedLayout.Of(UnitQueryKind.ObjectLayoutOfDefinition, UnitQueryKeys.Of(type.Definition.Key), type.Layout),
        // One with a finalizer is compiled whole (AddedTypeObstacleFinder).
        AppendedLayout.Of(UnitQueryKind.Finalizable, type.Identity.CanonicalName, false),
    ];
}
