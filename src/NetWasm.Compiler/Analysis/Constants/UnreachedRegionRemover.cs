// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A protected region that control never enters goes, as the foreach over an enumerator does once a folded type test sends
// every list or array the other way: its handler cannot run, and the rules that leave methods with protected regions
// alone then consider the method. What ended its handler may stand in no other code, so there a throw takes its place.
internal sealed class UnreachedRegionRemover(IControlFlowGraphBuilder graphs) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.ExceptionRegions.IsEmpty) return body;
        var entered = _graphs.Build(body).ReachableRegions.ToHashSet();
        var removed = body.ExceptionRegions.Where(region => !entered.Contains(region)).ToArray();
        return removed.Length == 0 ? body : body with
        {
            Instructions = [.. body.Instructions.Select(instruction =>
                EndsHandler(instruction) && removed.Any(region => Handles(region, instruction.Offset))
                    ? instruction with { Operation = CilOperation.Throw, Operand = new CilOperand.None() }
                    : instruction)],
            ExceptionRegions = [.. body.ExceptionRegions.Where(entered.Contains)],
        };
    }

    private static bool EndsHandler(CilInstruction instruction) =>
        instruction.Operation is CilOperation.EndFinally or CilOperation.EndFilter or CilOperation.Rethrow;

    // A filter's code ends where its handler starts.
    private static bool Handles(CilExceptionRegion region, int offset) =>
        offset >= (region.FilterOffset ?? region.HandlerOffset) && offset < region.HandlerOffset + region.HandlerLength;
}
