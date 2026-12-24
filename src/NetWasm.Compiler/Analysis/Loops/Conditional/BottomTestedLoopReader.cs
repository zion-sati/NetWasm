// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// goto test; start: body; i = i + 1; test: if (i < end) goto start, as for and foreach over arrays and spans compile. A loop
// that runs a fixed, small number of times is ConstantTripLoopUnroller's, which leaves no loop at all.
internal sealed class BottomTestedLoopReader(IElementwiseLoopHeaderReader headers, IFixedIterationCountReader counts) : IConditionalLoopReader
{
    private readonly IElementwiseLoopHeaderReader _headers = headers ?? throw new ArgumentNullException(nameof(headers));
    private readonly IFixedIterationCountReader _counts = counts ?? throw new ArgumentNullException(nameof(counts));

    public ConditionalLoop? Read(CilMethodBody method, BranchEntries entries, int jump, int nextLocal)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(entries);
        var test = ((CilOperand.BranchTarget)method.Instructions[jump].Operand).Offset;
        var condition = entries.Indices[test];
        // The loop's step takes the four instructions ahead of its test.
        return entries.Branches[test] == 1 && condition > jump + 4 && _headers.Read(method.Instructions, jump, condition) is { } header &&
            _counts.Read(method.Instructions, jump, header) is null or > ConstantTripLoopUnroller.MaximumTrips
            ? new ConditionalLoop(test, header, LoopPreparation.None, Repetition(method.Instructions, jump + 1, condition))
            : null;
    }

    // Up to the branch back, the first after the test's operands.
    private static LoopRepetition Repetition(ImmutableArray<CilInstruction> instructions, int first, int condition)
    {
        var last = condition;
        while (instructions[last].Operand is not CilOperand.BranchTarget) last++;
        return new(instructions[first..(last + 1)], condition - first);
    }
}
