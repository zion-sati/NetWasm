// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

// A query did when no more objects are left of any class its calls brought one of, not counting those that go in any case.
// The bodies the fusion inlined after may bring objects of other classes. Calls that brought none only grew the code: a
// constructor can be one whose object is replaceable in the called method alone, where more is known of its arguments.
internal sealed class BroughtObjectGainReader(INonEscapingAllocationReplacer objects, IMadeObjectReader made) : IQueryGainReader
{
    private readonly INonEscapingAllocationReplacer _objects = objects ?? throw new ArgumentNullException(nameof(objects));
    private readonly IMadeObjectReader _made = made ?? throw new ArgumentNullException(nameof(made));

    public ImmutableArray<bool> Read(CilMethodBody body, CilMethodBody opened, CilMethodBody fused, ImmutableArray<ImmutableHashSet<int>> owners)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(opened);
        ArgumentNullException.ThrowIfNull(fused);
        var (made, brought) = (_made.Read(body), _made.Read(opened));
        var (before, after) = (_made.Read(_objects.Rewrite(body)), _made.Read(_objects.Rewrite(fused)));
        return [.. owners.Select(lines => Gained(Of(made, lines), Of(brought, lines), Of(before, lines), Of(after, lines)))];
    }

    private static bool Gained(Dictionary<string, int> made, Dictionary<string, int> opened, Dictionary<string, int> before, Dictionary<string, int> after)
    {
        var brought = opened.Where(kind => kind.Value > made.GetValueOrDefault(kind.Key)).Select(static kind => kind.Key).ToArray();
        return brought.Length > 0 && brought.All(kind => after.GetValueOrDefault(kind) <= before.GetValueOrDefault(kind));
    }

    private static Dictionary<string, int> Of(ImmutableArray<MadeObject> objects, ImmutableHashSet<int> lines) =>
        objects.Where(made => lines.Contains(made.Line)).CountBy(static made => made.Class, StringComparer.Ordinal).ToDictionary(StringComparer.Ordinal);
}
