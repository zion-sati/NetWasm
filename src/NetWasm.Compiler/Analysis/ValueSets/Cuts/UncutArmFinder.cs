// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Cuts;

// The withheld arms there still is code to leave out of: not one that leads to a stop WithheldCodeCutter wrote. Cut again, a
// body with such arms only would come back changed though it is the same, and every later reduction would read it again.
internal sealed class UncutArmFinder(IWithheldArmFinder arms) : IWithheldArmFinder
{
    private readonly IWithheldArmFinder _arms = arms ?? throw new ArgumentNullException(nameof(arms));

    public ImmutableArray<WithheldArm> Find(ValueFlowMethod method, ValueFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(method);
        var stops = method.Body.ControlFlow.Graph.Blocks
            .Where(static block => block.Instructions is
                [{ Operation: CilOperation.LoadNull }, { Operand: CilOperand.NeverRuns { RuledOut: true } }])
            .Select(static block => block.StartOffset)
            .ToHashSet();
        return [.. _arms.Find(method, graph).Where(arm => !stops.Contains(arm.Target))];
    }
}
