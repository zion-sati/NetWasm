// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

// An ordered comparison is monotonic in the state, so the states' least and greatest values (in the comparison's order)
// decide it; where the shift could wrap, it is kept.
internal sealed class StateComparisonDecider(IComparisonOperationDecider<long> comparisons) : IStateComparisonDecider
{
    private readonly IComparisonOperationDecider<long> _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));

    public StateTestOutcome? Decide(CilOperation operation, CilOperand target, StateSet states, int start, int constant)
    {
        if (operation == CilOperation.BranchIfEqual) return Equal(states, start, constant, target, taken: true);
        if (operation == CilOperation.BranchIfNotEqual) return Equal(states, start, constant, target, taken: false);
        if (target is not CilOperand.BranchTarget) return null;
        var unsigned = operation is CilOperation.BranchIfGreaterThanUnsigned or
            CilOperation.BranchIfGreaterThanOrEqualUnsigned or CilOperation.BranchIfLessThanUnsigned or
            CilOperation.BranchIfLessThanOrEqualUnsigned;
        int least, greatest;
        if (unsigned)
        {
            // Unsigned, the shifted states at or above zero (the states from `start` up) order below the negative ones.
            var first = states.FirstAtLeast(start);
            least = unchecked(first < states.Count ? states[first] - start : states.Min - start);
            greatest = unchecked(first > 0 ? states[first - 1] - start : states.Max - start);
        }
        else
        {
            least = unchecked(states.Min - start);
            greatest = unchecked(states.Max - start);
        }
        if (_comparisons.Decide(operation, least, constant) is not { } low) return null;
        if ((long)states.Min - start < int.MinValue || (long)states.Max - start > int.MaxValue) return StateTestOutcome.Either;
        if (low != _comparisons.Decide(operation, greatest, constant)) return StateTestOutcome.Either;
        return low ? StateTestOutcome.Always(target) : StateTestOutcome.Never;
    }

    // Taken (as `taken` says) for the one state that equals the constant, the other way for the rest.
    private static StateTestOutcome Equal(StateSet states, int start, int constant, CilOperand target, bool taken)
    {
        var equal = states.Contains(unchecked(constant + start));
        if (equal && states.Count > 1) return StateTestOutcome.Either;
        return equal == taken ? StateTestOutcome.Always(target) : StateTestOutcome.Never;
    }
}
