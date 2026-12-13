// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The small integer types' CompareTo returns `m_value - value` (byte, sbyte, short, ushort, char), which its caller
// tests against zero: SpanHelpers.BinarySearch's `if (c == 0) return i; else if (c > 0) lo = i + 1;`. Where the
// operands' ranges rule out wrapping, `x - y` has the sign of x's order against y's, so it is a three-way comparison
// for tests against zero (sign-only). Operands of 32 bits or 64 qualify, each the load of a local or an argument.
internal sealed class DifferenceComparisonReader(IIntegerRangeAnalysis ranges) : IThreeWayComparisonReader
{
    private readonly IIntegerRangeAnalysis _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));

    public IEnumerable<KeyValuePair<int, ThreeWayComparison>> Read(
        ImmutableArray<CilInstruction> instructions,
        Func<ValidatedControlFlowGraph> validated)
    {
        ArgumentNullException.ThrowIfNull(validated);
        var differences = new Dictionary<int, int>();
        for (var index = 2; index < instructions.Length; index++)
        {
            if (instructions[index].Operation == CilOperation.Subtract && IsLoad(instructions[index - 2]) &&
                IsLoad(instructions[index - 1]) && !Same(instructions[index - 2], instructions[index - 1]))
            {
                differences.Add(instructions[index].Offset, index);
            }
        }
        // Only a body with a candidate needs its ranges.
        if (differences.Count == 0)
        {
            return [];
        }
        var graph = validated();
        var stacks = _ranges.StacksAt(graph, new HashSet<int>(differences.Keys));
        var comparisons = new List<KeyValuePair<int, ThreeWayComparison>>();
        foreach (var (offset, end) in differences)
        {
            // Code control never reaches has no ranges. A load of a 32-bit or 64-bit integer always has one.
            if (!stacks.TryGetValue(offset, out var stack))
            {
                continue;
            }
            var kinds = graph.InstructionEntryStacks[offset];
            if (kinds[^1] != kinds[^2] || IntegerRange.Of(kinds[^1]) is not { } bounds)
            {
                continue;
            }
            var left = stack[^2]!.Value;
            var right = stack[^1]!.Value;
            if (left.Low - right.High >= bounds.Low && left.High - right.Low <= bounds.High)
            {
                comparisons.Add(new(end, new(end - 2, instructions[end - 2], instructions[end - 1], Unsigned: false,
                    [-1, 0, 1], [instructions[end]], SignOnly: true)));
            }
        }
        return comparisons;
    }

    private static bool IsLoad(CilInstruction instruction) =>
        instruction.Operation is CilOperation.LoadLocal or CilOperation.LoadArgument;

    private static bool Same(CilInstruction first, CilInstruction second) =>
        first.Operation == second.Operation && first.Operand == second.Operand;
}
