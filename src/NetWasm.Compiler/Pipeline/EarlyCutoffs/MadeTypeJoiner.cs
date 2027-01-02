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

internal sealed class MadeTypeJoiner : IMadeTypeJoiner
{
    public UnitPlans Join(UnitPlans plans, ImmutableArray<CliTypeIdentity> types)
    {
        ArgumentNullException.ThrowIfNull(plans);
        if (types.IsEmpty) return plans;
        var (program, lists) = (plans.Program, plans.Program.AddedLists);
        return plans with
        {
            // The last full compile was asked only about the types it made. One with a finalizer is compiled whole (AddedTypeObstacleFinder).
            Layouts = new(new ExtendedDictionary<(UnitQueryKind Kind, string Key), ReadOnlyMemory<byte>>(plans.Layouts.Answers,
                types.Select(static type => AppendedLayout.Of(UnitQueryKind.Finalizable, type.CanonicalName, false))
                    .ToImmutableDictionary(static answer => (answer.Kind, answer.Key), static answer => (ReadOnlyMemory<byte>)answer.Answer))),
            Program = program with
            {
                AllocatedTypes = [.. program.AllocatedTypes, .. types],
                // The full compile listed those whose Type its code could ask an object of.
                AddedLists = lists with { Uninitialized = [.. lists.Uninitialized, .. types] },
            },
        };
    }
}
