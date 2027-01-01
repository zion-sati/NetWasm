// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

// The queries of a method with a loop. One that runs straight through, as a page's setup does, saves one object with each, for
// more code than the call had.
internal sealed class LoopingMethodCallReader(IQueryCallReader calls) : IQueryCallReader
{
    private readonly IQueryCallReader _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    public ImmutableArray<QueryCalls> Read(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return LoopSpans.Of(body).IsEmpty ? [] : _calls.Read(body);
    }
}
