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

internal sealed class AppendedTypeJoiner : IAppendedTypeJoiner
{
    public UnitPlans Join(UnitPlans plans, ImmutableArray<AppendedType> types)
    {
        ArgumentNullException.ThrowIfNull(plans);
        if (types.IsEmpty) return plans;
        var identities = types.Select(static type => type.Identity).ToArray();
        var classes = types.Where(static type => type is { IsAbstract: false, Identity.IsValueType: false }).Select(static type => type.Identity).ToArray();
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
                AllocatedTypes = [.. program.AllocatedTypes, .. classes],
                RuntimeTypes = [.. program.RuntimeTypes, .. identities],
                AppendedTypes = program.AppendedTypes.Union(identities),
                AppendedDefinitions = program.AppendedDefinitions.Union(types.Select(static type => type.Definition).OfType<EntityKey>()),
                AddedLists = new([.. program.AddedLists.Uninitialized, .. classes],
                    [.. program.AddedLists.Described, .. types.Select(static type => new MetadataTypeDescriptorLayout(type.Identity, type.TypeId))]),
            },
        };
    }
}
