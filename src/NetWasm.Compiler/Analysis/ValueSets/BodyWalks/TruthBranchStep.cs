// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// A branch on one value compares it to zero.
internal sealed class TruthBranchStep(IValueComparisonReader comparisons) : IValueFlowStep
{
    private readonly IValueComparisonReader _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));

    public IReadOnlyList<CilOperation> Operations { get; } =
        [CilOperation.BranchIfTrue, CilOperation.BranchIfFalse];

    public bool Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        walk.Parts.Tested = new(walk.Pop(), _comparisons.Read(instruction.Operation, 0)!.Value);
        return true;
    }
}
