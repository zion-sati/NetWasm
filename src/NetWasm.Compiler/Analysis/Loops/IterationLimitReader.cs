// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// Code that already works through whole vectors, as LINQ's sums and the span helpers do, leaves a loop over the few elements
// behind them: the test that ended the vectors bounds how many. The ranges at the loop's test have the counter's first value
// as their lowest. They are found when the first loop asks for its own.
internal sealed class IterationLimitReader(
    CilMethodBody body, IControlFlowGraphBuilder graphs, ITypedStackValidator stacks, IComparedValueRangesFactory ranges) : IIterationLimitReader
{
    private readonly CilMethodBody _body = body ?? throw new ArgumentNullException(nameof(body));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IComparedValueRangesFactory _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));
    private IComparedValueRanges? _compared;

    public long? Read(int test)
    {
        var branch = test;
        while (_body.Instructions[branch].Operand is not CilOperand.BranchTarget) branch++;
        var operation = _body.Instructions[branch].Operation;
        if (operation is not (CilOperation.BranchIfLessThanSigned or CilOperation.BranchIfLessThanOrEqualSigned)) return null;
        _compared ??= _ranges.Create(_body, _stacks.Validate(_graphs.Build(_body)));
        return _compared.Find(branch) is { } compared
            ? (long)(compared.Right.High - compared.Left.Low) + (operation == CilOperation.BranchIfLessThanOrEqualSigned ? 1 : 0)
            : null;
    }
}
