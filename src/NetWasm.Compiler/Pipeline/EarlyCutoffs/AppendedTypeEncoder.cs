// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class AppendedTypeEncoder : IAppendedTypeEncoder
{
    public ImmutableArray<AppendedType> Encode(AddedTypeLayouts layouts, ProgramNumbers numbers)
    {
        ArgumentNullException.ThrowIfNull(layouts);
        ArgumentNullException.ThrowIfNull(numbers);
        var fields = layouts.Fields.ToLookup(static field => field.Field, static field => field.Layout);
        return [.. layouts.Types.Select((type, position) => Encoded(type, IsNew(type),
            [.. Of(type), .. type.Definition.Fields.SelectMany(field => fields[field].Select(layout => AppendedLayout.Of(UnitQueryKind.InstanceFieldOfDefinition, UnitQueryKeys.Of(field), layout))),
                // The first type brings the values with their fields, and the instantiations' fields of them all, since several may hold one.
                .. position == 0 ? Shared(layouts) : []]))];

        // Of a generic type the program may have another instantiation, whose methods and fields it has too.
        // An array has none of its own.
        bool IsNew(AddedType type) => type.Identity.Shape == CliTypeShape.Named || type.Identity.Shape == CliTypeShape.GenericInstantiation &&
            !numbers.Types.Keys.Any(name => name.StartsWith(type.Identity.ElementType!.CanonicalName + "<", StringComparison.Ordinal));
    }

    private static IEnumerable<AppendedLayout> Shared(AddedTypeLayouts layouts) =>
        layouts.Values.Select(static value => AppendedLayout.Of(UnitQueryKind.ValueLayout, value.Type.CanonicalName, value))
            .Concat(layouts.Fields.ExceptBy(layouts.Types.SelectMany(static type => type.Definition.Fields), static field => field.Field)
                .Select(static field => AppendedLayout.Of(UnitQueryKind.InstanceFieldOfDefinition, UnitQueryKeys.Of(field.Field), field.Layout)))
            .Concat(layouts.InstantiatedFields.Select(static field => AppendedLayout.Of(UnitQueryKind.InstanceField, field.Field, field.Layout)));

    private static AppendedType Encoded(AddedType type, bool isNew, ImmutableArray<AppendedLayout> layouts) =>
        new(type.Identity, type.Layout.TypeId.Value, layouts) { Definition = isNew ? type.Definition.Key : null, IsAbstract = type.Identity.Shape is not (CliTypeShape.SzArray or CliTypeShape.Array) && (type.Definition.IsAbstract || type.Definition.IsByRefLike), IsDelegate = type.Definition.IsDelegate };

    private static IEnumerable<AppendedLayout> Of(AddedType type) =>
    [
        AppendedLayout.Of(UnitQueryKind.ObjectLayout, type.Identity.CanonicalName, type.Layout),
        AppendedLayout.Of(UnitQueryKind.ObjectLayoutLookup, type.Identity.CanonicalName, new UnitLookup<ObjectLayout>(true, type.Layout)),
        .. type.Identity.Shape != CliTypeShape.Named ? Array.Empty<AppendedLayout>() :
            [AppendedLayout.Of(UnitQueryKind.ObjectLayoutOfDefinition, UnitQueryKeys.Of(type.Definition.Key), type.Layout)],
        // One with a finalizer is compiled whole (AddedTypeObstacleFinder).
        AppendedLayout.Of(UnitQueryKind.Finalizable, type.Identity.CanonicalName, false),
    ];
}
