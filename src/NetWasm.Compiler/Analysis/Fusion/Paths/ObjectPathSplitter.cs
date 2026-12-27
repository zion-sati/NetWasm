// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

// An operator over an empty array returns the empty array and over any other its iterator. After the join the class of
// neither is known; on a path of its own, the iterator's is. The path left may go on to the code after the join by a branch
// alone, so the blocks are put in order: the value it brings there then comes right before the code that uses it.
internal sealed class ObjectPathSplitter(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IJoinedAllocationFinder joins,
    IJoinedValueUseFinder uses,
    IPathEndFinder ends,
    IPathLocalFinder locals,
    IPathCopier copier,
    IMethodRewriteRule layout) : IObjectPathSplitter
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IJoinedAllocationFinder _joins = joins ?? throw new ArgumentNullException(nameof(joins));
    private readonly IJoinedValueUseFinder _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IPathEndFinder _ends = ends ?? throw new ArgumentNullException(nameof(ends));
    private readonly IPathLocalFinder _locals = locals ?? throw new ArgumentNullException(nameof(locals));
    private readonly IPathCopier _copier = copier ?? throw new ArgumentNullException(nameof(copier));
    private readonly IMethodRewriteRule _layout = layout ?? throw new ArgumentNullException(nameof(layout));

    // The most instructions a path has copied, nops of rewritten code among them.
    internal const int MaximumLength = 256;

    public CilMethodBody Split(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var validated = _stacks.Validate(_graphs.Build(body));
        foreach (var allocation in _joins.Find(validated))
        {
            var limit = Math.Min(allocation.Join + MaximumLength, body.Instructions.Length);
            if (_ends.Find(body, allocation.Join, _uses.FindLast(validated, allocation.Join, limit), limit) is { } end)
            {
                return _layout.Rewrite(_copier.Copy(body, allocation, end, _locals.Find(validated.Graph, allocation.Join, end)));
            }
        }
        return body;
    }
}
