// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations;

// A store to a local whose value no load reads on any path, dropped: the value is popped instead. Paths run through the
// handlers a throw enters and the finallys a leave runs, so a store is kept for a load in either. An object replaced by
// its fields leaves such stores behind, as the reset of a replaced iterator does in the finally that disposes it; without
// them that finally is empty. A local whose address is taken can be read through it, and a pinned one keeps its
// object until it is overwritten, so their stores stay. A method with an exception filter stays as it is.
internal sealed class UnreachedStoreRewriter(
    IControlFlowGraphBuilder graphs,
    IReachingStores reachingStores,
    IAddressTakenVariableFinder addressTaken) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IReachingStores _reachingStores = reachingStores ?? throw new ArgumentNullException(nameof(reachingStores));
    private readonly IAddressTakenVariableFinder _addressTaken = addressTaken ?? throw new ArgumentNullException(nameof(addressTaken));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.ExceptionRegions.Any(static region => region.Kind == CilExceptionRegionKind.Filter)) return body;
        var addressed = _addressTaken.Find(body.Instructions);
        var stored = body.Instructions
            .Where(static instruction => instruction.Operation == CilOperation.StoreLocal)
            .Select(static instruction => ((CilOperand.Index)instruction.Operand).Value)
            .Where(local => !addressed.Contains((false, local)) && !body.PinnedLocals.Contains(local))
            .ToHashSet();
        if (stored.Count == 0 || _reachingStores.Resolve(_graphs.Build(body), stored) is not { } reaching) return body;

        var read = reaching.Values.SelectMany(static stores => stores).ToHashSet();
        var instructions = body.Instructions.ToArray();
        var changed = false;
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index] is not { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } } ||
                !stored.Contains(local) || read.Contains(instructions[index].Offset))
            {
                continue;
            }
            instructions[index] = instructions[index] with { Operation = CilOperation.Pop, Operand = new CilOperand.None() };
            changed = true;
        }
        return changed ? body with { Instructions = [.. instructions] } : body;
    }
}
