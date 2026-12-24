// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>Compares methods' exception groups as units keep them.</summary>
internal static class UnitExceptionGroups
{
    // Whether two methods' groups are laid out alike, group by group and clause by clause;
    // where the groups sit in the body may move.
    internal static bool Same(ImmutableArray<UnitExceptionGroup> before, ImmutableArray<UnitExceptionGroup> now) =>
        before.Length == now.Length && before.Zip(now).All(pair =>
            pair.First.Id == pair.Second.Id && pair.First.Parent == pair.Second.Parent &&
            pair.First.Regions.SequenceEqual(pair.Second.Regions));
}
