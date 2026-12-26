// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed class RunningLayoutComparer : IRunningLayoutComparer
{
    private static readonly ImmutableHashSet<UnitQueryKind> Objects =
    [
        UnitQueryKind.ObjectLayout, UnitQueryKind.ObjectLayoutOfDefinition, UnitQueryKind.ValueLayout,
        UnitQueryKind.InstanceField, UnitQueryKind.InstanceFieldOfDefinition,
    ];

    public string? Difference(UnitKeptLayouts running, UnitKeptLayouts compiled)
    {
        ArgumentNullException.ThrowIfNull(running);
        ArgumentNullException.ThrowIfNull(compiled);
        return running.Answers.Where(answer => Objects.Contains(answer.Key.Kind) && compiled.Answers.TryGetValue(answer.Key, out var now) &&
            !now.Span.SequenceEqual(answer.Value.Span)).Select(static answer => answer.Key.Key).Order(StringComparer.Ordinal).FirstOrDefault();
    }
}
