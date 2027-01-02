// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// Code that already works through whole vectors, as LINQ's sums and the span helpers do, leaves a loop over the few elements
// behind them: the test that ended the vectors bounds how many. The ranges at the loop's test have the counter's first value
// as their lowest.
internal sealed class IterationLimitReader(CilMethodBody body, Lazy<IComparedValueRanges> ranges) : IIterationLimitReader
{
    private readonly CilMethodBody _body = body ?? throw new ArgumentNullException(nameof(body));
    private readonly Lazy<IComparedValueRanges> _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));

    public long? Read(int jump, int test)
    {
        var branch = test;
        while (_body.Instructions[branch].Operand is not CilOperand.BranchTarget) branch++;
        var operation = _body.Instructions[branch].Operation;
        if (operation is not (CilOperation.BranchIfLessThanSigned or CilOperation.BranchIfLessThanOrEqualSigned)) return null;
        return _ranges.Value.Find(branch) is { } compared
            ? (long)(compared.Right.High - compared.Left.Low) + (operation == CilOperation.BranchIfLessThanOrEqualSigned ? 1 : 0)
            : null;
    }
}
