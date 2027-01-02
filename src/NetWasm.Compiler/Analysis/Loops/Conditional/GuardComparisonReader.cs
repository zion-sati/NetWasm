// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// A two-operand branch compares its operands; brtrue and brfalse test the comparison just before them, or the value they
// take against zero. An iteration matches where the branch is taken or where it is not, and brfalse is taken for zero.
internal sealed class GuardComparisonReader(IComparisonTestReader tests) : IGuardComparisonReader
{
    private readonly IComparisonTestReader _tests = tests ?? throw new ArgumentNullException(nameof(tests));

    public IReadOnlyList<GuardComparison> Read(CilInstruction[] body, int start, LoopGuard guard)
    {
        ArgumentNullException.ThrowIfNull(body);
        var branch = body[guard.Branch].Operation;
        var negated = !guard.Taken;
        if (_tests.Read(branch, negated) is { } test) return [new(test, start, guard.Branch, AgainstZero: false)];
        negated ^= branch == CilOperation.BranchIfFalse;
        var last = guard.Branch - 1;
        while (last >= start && body[last].Operation == CilOperation.Nop) last--;
        return last >= start && _tests.Read(body[last].Operation, negated) is { } compared
            ? [new(compared, start, last, AgainstZero: false)]
            : [new(new(negated ? ComparisonRelation.Equal : ComparisonRelation.NotEqual, UnsignedIntegers: false, Unordered: !negated), start, guard.Branch, AgainstZero: true)];
    }
}
