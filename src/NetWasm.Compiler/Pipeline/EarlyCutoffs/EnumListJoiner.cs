// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EnumListJoiner : IEnumListJoiner
{
    public UnitPlans Join(UnitPlans plans, AppendedLayout? enums)
    {
        ArgumentNullException.ThrowIfNull(plans);
        return enums is null ? plans : plans with
        {
            Layouts = new(new ExtendedDictionary<(UnitQueryKind Kind, string Key), ReadOnlyMemory<byte>>(plans.Layouts.Answers,
                ImmutableDictionary<(UnitQueryKind Kind, string Key), ReadOnlyMemory<byte>>.Empty.Add((enums.Kind, enums.Key), enums.Answer))),
        };
    }
}
