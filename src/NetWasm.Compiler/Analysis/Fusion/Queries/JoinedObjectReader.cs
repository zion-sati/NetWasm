// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Fusion.Paths;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

// The objects that meet another value, those one call made together. The call that made one may have been inlined before
// anything was fused, and a fusion kept for the objects it removed may have brought another.
internal sealed class JoinedObjectReader(
    IControlFlowGraphBuilder graphs, ITypedStackValidator stacks, IJoinedAllocationFinder joins) : IQueryCallReader
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IJoinedAllocationFinder _joins = joins ?? throw new ArgumentNullException(nameof(joins));

    public ImmutableArray<QueryCalls> Read(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return
        [
            .. _joins.Find(_stacks.Validate(_graphs.Build(body)))
                .Select(joined => body.Instructions[joined.End])
                .GroupBy(static made => made.LineOffset, static made => made.Offset)
                .Select(static line => new QueryCalls([.. line], [line.Key])),
        ];
    }
}
