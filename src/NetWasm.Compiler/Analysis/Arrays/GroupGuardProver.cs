// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays;

// It reads the ranges of the operands in the code as written, so it relies on no plan: a subtraction the analysis has no
// range for is not proven.
internal sealed class GroupGuardProver(IIntegerRangeAnalysis ranges) : IGroupGuardProver
{
    private readonly IIntegerRangeAnalysis _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));

    public ImmutableHashSet<int> Prove(ValidatedControlFlowGraph controlFlow, IReadOnlySet<int> subtractions)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentNullException.ThrowIfNull(subtractions);
        var proven = ImmutableHashSet.CreateBuilder<int>();
        foreach (var (offset, stack) in _ranges.StacksAt(controlFlow, subtractions))
        {
            if (stack is [.., { } bound, { } taken] &&
                IntegerRange.Int32.Contains(bound.Low - taken.High) && IntegerRange.Int32.Contains(bound.High - taken.Low))
            {
                proven.Add(offset);
            }
        }
        return proven.ToImmutable();
    }
}
