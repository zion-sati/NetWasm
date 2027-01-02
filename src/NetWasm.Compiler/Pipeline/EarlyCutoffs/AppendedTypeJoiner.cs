// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class AppendedTypeJoiner(INullableTypeResolver nullableTypes) : IAppendedTypeJoiner
{
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ?? throw new ArgumentNullException(nameof(nullableTypes));

    public UnitPlans Join(UnitPlans plans, ImmutableArray<AppendedType> types)
    {
        ArgumentNullException.ThrowIfNull(plans);
        if (types.IsEmpty) return plans;
        var identities = types.Select(static type => type.Identity).ToArray();
        // An object of a nullable is one of the value in it.
        var objects = types.Where(type => !type.IsAbstract && _nullableTypes.Resolve(type.Identity) is null).Select(static type => type.Identity).ToArray();
        var numbered = types.ToLookup(static type => type.Identity.Shape != CliTypeShape.Named, static type => new MetadataTypeDescriptorLayout(type.Identity, type.TypeId));
        var program = plans.Program;
        return plans with
        {
            // No other type is within an added one's range.
            Numbers = plans.Numbers with
            {
                Types = plans.Numbers.Types.SetItems(types.Select(static type =>
                    KeyValuePair.Create(type.Identity.CanonicalName, new TypeNumber(type.TypeId, type.TypeId)))),
            },
            Layouts = new(new ExtendedDictionary<(UnitQueryKind Kind, string Key), ReadOnlyMemory<byte>>(plans.Layouts.Answers,
                types.SelectMany(static type => type.Layouts).ToImmutableDictionary(static layout => (layout.Kind, layout.Key),
                    static layout => (ReadOnlyMemory<byte>)layout.Answer))),
            Program = program with
            {
                AllocatedTypes = [.. program.AllocatedTypes, .. objects],
                RuntimeTypes = [.. program.RuntimeTypes, .. identities],
                AppendedTypes = program.AppendedTypes.Union(identities),
                AppendedDefinitions = program.AppendedDefinitions.Union(types.Select(static type => type.Definition).OfType<EntityKey>()),
                AddedLists = new([.. program.AddedLists.Uninitialized, .. objects], [.. program.AddedLists.Constructed, .. numbered[true]],
                    [.. program.AddedLists.Described, .. numbered[false]])
                {
                    Delegates = [.. program.AddedLists.Delegates, .. types.Where(static type => type.IsDelegate).Select(static type => type.Identity)],
                },
            },
        };
    }
}
