// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

internal sealed class AllocationPathCopier(
    IJoinedValueUseFinder uses, IPathEndFinder ends, IPathLocalFinder locals, IPathCopier copier) : IAllocationPathCopier
{
    private readonly IJoinedValueUseFinder _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IPathEndFinder _ends = ends ?? throw new ArgumentNullException(nameof(ends));
    private readonly IPathLocalFinder _locals = locals ?? throw new ArgumentNullException(nameof(locals));
    private readonly IPathCopier _copier = copier ?? throw new ArgumentNullException(nameof(copier));

    // The most instructions a path has copied. Nops don't count: generic math that folds away leaves many times more of them than code.
    internal const int MaximumLength = 256;

    public CilMethodBody? Copy(ValidatedControlFlowGraph validated, JoinedAllocation allocation)
    {
        ArgumentNullException.ThrowIfNull(validated);
        var body = validated.Graph.MethodBody;
        var limit = LimitAfter(body, allocation.Join);
        return _ends.Find(body, allocation.Join, _uses.FindLast(validated, allocation.Join, limit), limit) is { } end
            ? _copier.Copy(body, allocation, end, _locals.Find(validated.Graph, allocation.Join, end))
            : null;
    }

    private static int LimitAfter(CilMethodBody body, int join)
    {
        var limit = join;
        for (var length = 0; limit < body.Instructions.Length && length < MaximumLength; limit++)
        {
            if (body.Instructions[limit].Operation != CilOperation.Nop) length++;
        }
        return limit;
    }
}
