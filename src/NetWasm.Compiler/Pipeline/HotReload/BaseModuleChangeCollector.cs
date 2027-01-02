// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

// Only where the data lies is kept: a later edit may write it again, and the module an edit leaves has what holds now.
internal sealed class BaseModuleChangeCollector : IBaseModuleChangeCollector
{
    public BaseModuleChanges? Collect(string? wholeModule, BaseModuleChanges? earlier, PatchContent edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        earlier ??= new(edit.From, [], [], null);
        return earlier.Base != wholeModule ? null : earlier with
        {
            Functions = [.. earlier.Functions.Union(edit.Functions).Order()],
            Data = Joined(earlier.Data.Concat(edit.Data.Concat(edit.OwnData).Select(static segment => new DataRange(segment.Address, segment.Data.Length)))),
            StateInitializer = edit.StateInitializer ?? earlier.StateInitializer,
        };
    }

    private static ImmutableArray<DataRange> Joined(IEnumerable<DataRange> ranges)
    {
        var joined = ImmutableArray.CreateBuilder<DataRange>();
        foreach (var range in ranges.Where(static range => range.Length != 0).OrderBy(static range => range.Address))
        {
            if (joined.Count != 0 && joined[^1] is var last && range.Address <= last.End)
                joined[^1] = last with { Length = Math.Max(last.End, range.End) - last.Address };
            else joined.Add(range);
        }
        return joined.ToImmutable();
    }
}
