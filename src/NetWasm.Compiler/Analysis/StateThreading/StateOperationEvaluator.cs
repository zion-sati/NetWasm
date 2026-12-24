// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// What a compiler tests a state with: comparisons, and the arithmetic that moves its cases to 0 first.
internal sealed class StateOperationEvaluator(IComparisonOperationDecider<long> comparisons) : IStateOperationEvaluator
{
    private readonly IComparisonOperationDecider<long> _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));

    // Two int32s order as unsigned numbers the same way when both are extended to 64 bits with their signs.
    public int? Evaluate(CilOperation operation, int left, int right) => operation switch
    {
        CilOperation.Add => unchecked(left + right),
        CilOperation.Subtract => unchecked(left - right),
        CilOperation.BitwiseAnd => left & right,
        CilOperation.BitwiseOr => left | right,
        _ => _comparisons.Decide(operation, left, right) switch
        {
            true => 1,
            false => 0,
            null => null,
        },
    };
}
