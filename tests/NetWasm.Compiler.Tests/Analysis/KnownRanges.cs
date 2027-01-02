// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Tests.Analysis;

// What each instruction's operands hold, as a test gives it; an instruction it gives nothing for is never reached.
internal sealed class KnownRanges(Dictionary<int, IntegerRange?[]> stacks) : IIntegerRangeAnalysis
{
    public int Runs { get; private set; }

    public IReadOnlyDictionary<int, ImmutableArray<IntegerRange?>> StacksAt(ValidatedControlFlowGraph controlFlow, IReadOnlySet<int> offsets)
    {
        Runs++;
        return stacks.Where(stack => offsets.Contains(stack.Key)).ToDictionary(static stack => stack.Key, static stack => stack.Value.ToImmutableArray());
    }
}
