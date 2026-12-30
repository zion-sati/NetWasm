// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

// The rounds, then the fusions of the queries left, one pass after another.
internal sealed class QueryFusionRounds(IInliningRounds rounds, IEnumerable<IQueryFusionPass> passes) : IInliningRounds
{
    private readonly IInliningRounds _rounds = rounds ?? throw new ArgumentNullException(nameof(rounds));
    private readonly ImmutableArray<IQueryFusionPass> _passes = [.. passes ?? throw new ArgumentNullException(nameof(passes))];

    public CilMethodBody Inline(ManagedMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var body = _rounds.Inline(method);
        var progress = new QueryFusionProgress(body, ImmutableDictionary<int, int>.Empty, (long)QueryFusionPass.WorkFactor * body.NonNopInstructionCount);
        return _passes.Aggregate(progress, (fused, pass) => pass.Fuse(method.Method, fused)).Body;
    }
}
