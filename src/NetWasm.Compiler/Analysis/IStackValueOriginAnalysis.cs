// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis;

internal interface IStackValueOriginAnalysis
{
    // Where the values on a body's evaluation stacks come from and go to, across its joins (StackValueOrigins).
    StackValueOrigins Analyze(ValidatedControlFlowGraph validated);
}

// Facts about one body, by instruction index: the instruction that pushed each value an instruction starts with, where
// every path into it brings the value that one instruction pushed, and every instruction that takes (or drops) a value
// an instruction pushed, on any path; a throw drops the values under its exception unused. A value that also goes where
// its uses are not followed (into a join that meets another value, or past an instruction whose stack effect is not
// known) has no consumers to tell.
internal sealed record StackValueOrigins(
    ImmutableArray<ImmutableArray<int>> Producers,
    IReadOnlyDictionary<int, ImmutableHashSet<int>> Consumers,
    IReadOnlySet<int> Escaped)
{
    // The instruction that pushed the value in `slot`, counted from the bottom of the consumer's entry stack, on every
    // path to the consumer, if one did; none for an instruction no path reaches.
    public int? Producer(int consumer, int slot) =>
        Producers[consumer] is var stack && (uint)slot < (uint)stack.Length && stack[slot] >= 0 ? stack[slot] : null;

    // The instructions that take the values the producer pushes, on any path, when nothing else does.
    public ImmutableHashSet<int>? ConsumersOf(int producer) =>
        Escaped.Contains(producer) ? null : Consumers.GetValueOrDefault(producer, []);

    // The instruction that pushed the value in `slot` on every path to the consumer, when the consumer is the only
    // instruction that takes what it pushes: a rewrite of the two then changes no other use.
    public int? SoleProducer(int consumer, int slot) =>
        Producer(consumer, slot) is { } producer && ConsumersOf(producer) is { Count: 1 } consumers &&
        consumers.Contains(consumer)
            ? producer
            : null;
}
