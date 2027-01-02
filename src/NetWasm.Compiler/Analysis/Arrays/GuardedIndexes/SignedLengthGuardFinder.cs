// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;

// A signed guard bounds its index by the array's length only from above; it is one where the index's range keeps it from
// going below zero.
internal sealed class SignedLengthGuardFinder(ISignedLengthGuardReader guards, IIntegerRangeAnalysis ranges) : IArrayIndexGuardFinder
{
    private readonly ISignedLengthGuardReader _guards = guards ?? throw new ArgumentNullException(nameof(guards));
    private readonly IIntegerRangeAnalysis _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));

    public IReadOnlyDictionary<int, ArrayIndexGuard> Find(ValidatedControlFlowGraph controlFlow, IReadOnlyList<BasicBlock> reached)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentNullException.ThrowIfNull(reached);
        var guards = _guards.Read(controlFlow, reached);
        if (guards.IsEmpty) return new Dictionary<int, ArrayIndexGuard>();
        var stacks = _ranges.StacksAt(controlFlow, guards.Select(static guard => guard.Branch.Offset).ToHashSet());
        return guards
            .Where(guard => stacks.TryGetValue(guard.Branch.Offset, out var stack) && stack[^(guard.IndexFromTop + 1)] is { Low: var low } && low >= 0)
            .ToDictionary(static guard => guard.Block, static guard => guard.Guard);
    }
}
