// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// The compiler's form of a branch whose arms only compute a value: each arm's where the condition can choose it.
internal sealed class SelectStep : IValueFlowStep
{
    public IReadOnlyList<CilOperation> Operations { get; } =
        [CilOperation.Select];

    public bool Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        var condition = walk.Pop().Source;
        var whenZero = walk.Take();
        var whenNot = walk.Take();
        walk.Join(instruction,
            new ValueEdge(whenNot, default) { Gates = [new(condition, ValueSet.NotZero)] },
            new ValueEdge(whenZero, default) { Gates = [new(condition, ValueSet.Zero)] });
        return true;
    }
}
