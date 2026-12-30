// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

internal sealed class CallLineOwnerFinder : IQueryOwnerFinder
{
    public ImmutableArray<ImmutableHashSet<int>> Find(CilMethodBody body, ImmutableArray<QueryCalls> queries)
    {
        ArgumentNullException.ThrowIfNull(body);
        return [.. queries.Select(static query => query.Lines)];
    }
}
