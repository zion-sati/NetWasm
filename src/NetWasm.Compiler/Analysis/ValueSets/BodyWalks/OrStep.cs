// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// The compiler computes a || b as one branch on an or. The result is zero where both of them are, and not zero where one is
// not: 1 for two conditions, and any value but zero for other numbers.
internal sealed class OrStep : IValueFlowStep
{
    public IReadOnlyList<CilOperation> Operations { get; } =
        [CilOperation.BitwiseOr];

    public bool Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        var second = walk.Take();
        var first = walk.Take();
        var notZero = first.IsBoolean && second.IsBoolean
            ? ValueSource.Constant(ValueSet.Of(1))
            : ValueSource.Any("bitwise arithmetic") with { Values = ValueSet.NotZero };
        walk.Join(instruction,
            new ValueEdge(notZero, default) { Gates = [new(first, ValueSet.NotZero)] },
            new ValueEdge(notZero, default) { Gates = [new(second, ValueSet.NotZero)] },
            new ValueEdge(ValueSource.Constant(ValueSet.Zero), default) { Gates = [new(first, ValueSet.Zero), new(second, ValueSet.Zero)] });
        return true;
    }
}
