// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

// A query did when it makes fewer objects of some class.
internal sealed class RemovedObjectGainReader(IMadeObjectReader made) : IQueryGainReader
{
    private readonly IMadeObjectReader _made = made ?? throw new ArgumentNullException(nameof(made));

    public ImmutableArray<bool> Read(CilMethodBody body, CilMethodBody opened, CilMethodBody fused, ImmutableArray<ImmutableHashSet<int>> owners)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(fused);
        var (before, after) = (_made.Read(body), _made.Read(fused));
        return [.. owners.Select(lines => before.Where(made => lines.Contains(made.Line)).CountBy(static made => made.Class, StringComparer.Ordinal)
            .Any(kind => after.Count(made => made.Class == kind.Key && lines.Contains(made.Line)) < kind.Value))];
    }
}
