// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// `(uint)i < (uint)n` says what `i < n` does where neither is negative, and the rules for counted loops read the latter. Only a
// loop's own test changes: the bounds check of a span is known by its unsigned one.
internal sealed class LoopTestSigner(
    IUnsignedLoopTestFinder tests, IControlFlowGraphBuilder graphs, ITypedStackValidator stacks, IIntegerRangeAnalysis ranges) : IMethodRewriteRule
{
    private readonly IUnsignedLoopTestFinder _tests = tests ?? throw new ArgumentNullException(nameof(tests));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IIntegerRangeAnalysis _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        var tests = _tests.Find(body);
        if (tests.Count == 0) return body;
        var signed = _ranges.StacksAt(_stacks.Validate(_graphs.Build(body)), tests)
            .Where(static test => test.Value[^2]?.Low >= 0 && test.Value[^1]?.Low >= 0)
            .Select(static test => test.Key).ToHashSet();
        return signed.Count == 0
            ? body
            : body with
            {
                Instructions = [.. body.Instructions.Select(instruction => signed.Contains(instruction.Offset)
                    ? instruction with { Operation = CilOperation.BranchIfLessThanSigned }
                    : instruction)],
            };
    }
}
