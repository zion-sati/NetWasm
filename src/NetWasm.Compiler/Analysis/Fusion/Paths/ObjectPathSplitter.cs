// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

// An operator over an empty array returns the empty array and over any other its iterator. After the join the class of
// neither is known; on a path of its own, the iterator's is. The path left may go on to the code after the join by a branch
// alone, so the blocks are put in order: the value it brings there then comes right before the code that uses it.
//
// Splits one path for each query, which are given by the lines whose objects are each one's.
internal sealed class ObjectPathSplitter(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IJoinedAllocationFinder joins,
    IAllocationPathCopier paths,
    IMethodRewriteRule layout,
    ImmutableArray<ImmutableHashSet<int>> owners) : IObjectPathSplitter
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IJoinedAllocationFinder _joins = joins ?? throw new ArgumentNullException(nameof(joins));
    private readonly IAllocationPathCopier _paths = paths ?? throw new ArgumentNullException(nameof(paths));
    private readonly IMethodRewriteRule _layout = layout ?? throw new ArgumentNullException(nameof(layout));

    public CilMethodBody Split(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var split = owners.Aggregate(body, SplitFor);
        return ReferenceEquals(split, body) ? body : _layout.Rewrite(split);
    }

    private CilMethodBody SplitFor(CilMethodBody body, ImmutableHashSet<int> lines)
    {
        var validated = _stacks.Validate(_graphs.Build(body));
        return _joins.Find(validated)
            .Where(allocation => lines.Contains(body.Instructions[allocation.End].LineOffset))
            .Select(allocation => _paths.Copy(validated, allocation))
            .FirstOrDefault(static copied => copied is not null) ?? body;
    }
}
