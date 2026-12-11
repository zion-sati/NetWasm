// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The integer types' CompareTo, made selects (RepeatedConditionOperandReuser, ConditionalSelectRewriter) and inlined,
// leaves `select(-1, select(1, 0, x > y), x < y)`: a select over constants, comparisons of two values (either way round)
// and selects on those comparisons, which takes one value for each ordering of the two.
internal sealed class SelectChainComparisonReader : IThreeWayComparisonReader
{
    // The instructions a chain may take: two nested selects of constants over two comparisons, with room to spare.
    internal const int ChainInstructionLimit = 16;

    public IEnumerable<KeyValuePair<int, ThreeWayComparison>> Read(
        ImmutableArray<CilInstruction> instructions,
        Func<ValidatedControlFlowGraph> validated)
    {
        ArgumentNullException.ThrowIfNull(validated);
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index].Operation == CilOperation.Select && Read(instructions, index) is { } chain)
            {
                yield return new(index, chain);
            }
        }
    }

    private enum Ordering
    {
        Less,
        Equal,
        Greater,
    }

    // The chain ending at a select, read from the instructions alone.
    private static ThreeWayComparison? Read(ImmutableArray<CilInstruction> instructions, int end)
    {
        var comparisons = new List<(CilInstruction Comparison, CilInstruction Left, CilInstruction Right)>();
        if (Node.Read(instructions, comparisons, end, end - ChainInstructionLimit) is not Selection node)
        {
            return null;
        }
        var (_, left, right) = comparisons[0];
        if (Same(left, right))
        {
            return null;
        }
        bool? unsigned = null;
        foreach (var (comparison, first, second) in comparisons)
        {
            if (!(Same(first, left) && Same(second, right)) && !(Same(first, right) && Same(second, left)))
            {
                return null;
            }
            if (comparison.Operation == CilOperation.CompareEqual)
            {
                continue;
            }
            var isUnsigned = comparison.Operation is CilOperation.CompareGreaterThanUnsigned or CilOperation.CompareLessThanUnsigned;
            if (unsigned is { } known && known != isUnsigned)
            {
                return null;
            }
            unsigned = isUnsigned;
        }
        return new(node.Start, left, right, unsigned ?? false,
            [node.Value(Ordering.Less, left), node.Value(Ordering.Equal, left), node.Value(Ordering.Greater, left)],
            [.. comparisons.Select(static comparison => comparison.Comparison)],
            SignOnly: false);
    }

    private static bool Same(CilInstruction first, CilInstruction second) =>
        first.Operation == second.Operation && first.Operand == second.Operand;

    // One value of a chain, ending at an instruction.
    private abstract record Node(int Start)
    {
        // The value when the first value compared (left) and the other stand in this order.
        public abstract int Value(Ordering ordering, CilInstruction left);

        // In a valid body the values an instruction pops are pushed at or after the first instruction, as the stack is
        // empty there, so a read that keeps to whole values stays at or after it.
        public static Node? Read(
            ImmutableArray<CilInstruction> instructions,
            List<(CilInstruction Comparison, CilInstruction Left, CilInstruction Right)> comparisons,
            int end,
            int floor)
        {
            if (end <= floor)
            {
                return null;
            }
            var instruction = instructions[end];
            switch (instruction.Operation)
            {
                case CilOperation.LoadInt32:
                    return new Constant(end, ((CilOperand.ConstantI4)instruction.Operand).Value);
                case CilOperation.CompareEqual or CilOperation.CompareGreaterThanSigned or
                    CilOperation.CompareGreaterThanUnsigned or CilOperation.CompareLessThanSigned or
                    CilOperation.CompareLessThanUnsigned when IsLoad(instructions[end - 2]) && IsLoad(instructions[end - 1]):
                    comparisons.Add((instruction, instructions[end - 2], instructions[end - 1]));
                    return new Comparison(end - 2, instruction.Operation, instructions[end - 2]);
                case CilOperation.Select:
                    if (Read(instructions, comparisons, end - 1, floor) is not Comparison condition ||
                        Read(instructions, comparisons, condition.Start - 1, floor) is not { } whenFalse ||
                        Read(instructions, comparisons, whenFalse.Start - 1, floor) is not { } whenTrue)
                    {
                        return null;
                    }
                    return new Selection(whenTrue.Start, whenTrue, whenFalse, condition);
                default:
                    return null;
            }
        }

        private static bool IsLoad(CilInstruction instruction) =>
            instruction.Operation is CilOperation.LoadLocal or CilOperation.LoadArgument;
    }

    private sealed record Constant(int Start, int Number) : Node(Start)
    {
        public override int Value(Ordering ordering, CilInstruction left) => Number;
    }

    // Operation over First and the other value, 1 when it holds.
    private sealed record Comparison(int Start, CilOperation Operation, CilInstruction First) : Node(Start)
    {
        public override int Value(Ordering ordering, CilInstruction left)
        {
            // The order of First and the other value.
            var order = First.Operation == left.Operation && First.Operand == left.Operand ? ordering : ordering switch
            {
                Ordering.Less => Ordering.Greater,
                Ordering.Greater => Ordering.Less,
                _ => Ordering.Equal,
            };
            return Operation switch
            {
                CilOperation.CompareEqual => order == Ordering.Equal,
                CilOperation.CompareGreaterThanSigned or CilOperation.CompareGreaterThanUnsigned => order == Ordering.Greater,
                _ => order == Ordering.Less,
            } ? 1 : 0;
        }
    }

    private sealed record Selection(int Start, Node WhenTrue, Node WhenFalse, Comparison Condition) : Node(Start)
    {
        public override int Value(Ordering ordering, CilInstruction left) =>
            Condition.Value(ordering, left) != 0 ? WhenTrue.Value(ordering, left) : WhenFalse.Value(ordering, left);
    }
}
