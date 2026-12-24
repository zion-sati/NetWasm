// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ThreeWayTests;

internal sealed class ThreeWayTestDecider(IComparisonOperationDecider<long> comparisons) : IThreeWayTestDecider
{
    private readonly IComparisonOperationDecider<long> _comparisons =
        comparisons ?? throw new ArgumentNullException(nameof(comparisons));

    // What the test becomes for the comparison, from source: one branch on the comparison's values the test's orderings take,
    // or their comparison, negated where it holds for the other orderings.
    public List<CilInstruction> Decide(ThreeWayTest test, ThreeWayComparison comparison, CilInstruction source)
    {
        ArgumentNullException.ThrowIfNull(test);
        ArgumentNullException.ThrowIfNull(comparison);
        ArgumentNullException.ThrowIfNull(source);
        var less = Taken(test, comparison.Values[0]);
        var equal = Taken(test, comparison.Values[1]);
        var greater = Taken(test, comparison.Values[2]);
        var branch = test.Use.Operand is CilOperand.BranchTarget;
        List<CilInstruction> decided;
        // A test every ordering takes is a jump or 1; one none takes, nothing, where a branch to the test may still
        // land, or 0.
        if (less == equal && equal == greater)
        {
            decided = [branch
                ? less
                    ? source with { Operation = CilOperation.Branch, Operand = test.Use.Operand }
                    : source with { Operation = CilOperation.Nop, Operand = new CilOperand.None() }
                : source with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(less ? 1 : 0) }];
        }
        else if (branch)
        {
            decided =
            [
                source with { Operation = comparison.Left.Operation, Operand = comparison.Left.Operand },
                source with { Operation = comparison.Right.Operation, Operand = comparison.Right.Operand },
                source with
                {
                    Operation = (less, equal, greater) switch
                    {
                        (true, false, false) => comparison.Unsigned ? CilOperation.BranchIfLessThanUnsigned : CilOperation.BranchIfLessThanSigned,
                        (false, true, false) => CilOperation.BranchIfEqual,
                        (false, false, true) => comparison.Unsigned ? CilOperation.BranchIfGreaterThanUnsigned : CilOperation.BranchIfGreaterThanSigned,
                        (true, true, false) => comparison.Unsigned ? CilOperation.BranchIfLessThanOrEqualUnsigned : CilOperation.BranchIfLessThanOrEqualSigned,
                        (false, true, true) => comparison.Unsigned ? CilOperation.BranchIfGreaterThanOrEqualUnsigned : CilOperation.BranchIfGreaterThanOrEqualSigned,
                        _ => CilOperation.BranchIfNotEqual,
                    },
                    Operand = test.Use.Operand,
                },
            ];
        }
        else
        {
            // The one ordering that passes, or the one that fails when two pass.
            var negated = (less ? 1 : 0) + (equal ? 1 : 0) + (greater ? 1 : 0) == 2;
            decided =
            [
                source with { Operation = comparison.Left.Operation, Operand = comparison.Left.Operand },
                source with { Operation = comparison.Right.Operation, Operand = comparison.Right.Operand },
                source with
                {
                    Operation = (less != negated, equal != negated) switch
                    {
                        (true, _) => comparison.Unsigned ? CilOperation.CompareLessThanUnsigned : CilOperation.CompareLessThanSigned,
                        (_, true) => CilOperation.CompareEqual,
                        _ => comparison.Unsigned ? CilOperation.CompareGreaterThanUnsigned : CilOperation.CompareGreaterThanSigned,
                    },
                    Operand = new CilOperand.None(),
                },
            ];
            if (negated)
            {
                decided.Add(source with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(0) });
                decided.Add(source with { Operation = CilOperation.CompareEqual, Operand = new CilOperand.None() });
            }
        }
        if (test.Use.Operation == CilOperation.Select)
        {
            decided.Add(test.Use);
        }
        return decided;
    }

    // Whether the test passes for a value: a one-operand test on the value itself, else its comparison with the
    // constant (ThreeWayTestReader takes only comparisons the decider decides).
    private bool Taken(ThreeWayTest test, int value) => test.Use.Operation switch
    {
        CilOperation.BranchIfTrue or CilOperation.Select => value != 0,
        CilOperation.BranchIfFalse => value == 0,
        _ => _comparisons.Decide(test.Use.Operation, value, test.Against) == true,
    };
}
