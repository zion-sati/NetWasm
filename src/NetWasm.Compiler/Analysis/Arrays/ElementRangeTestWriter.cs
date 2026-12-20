// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IElementRangeTestWriter
{
    // A test that pushes 1 where a counted loop's element accesses could fall outside their arrays (ElementRangeTest).
    ElementRangeTest Write(ByRefLoopCondition range, int? initial, IReadOnlyList<ElementRun> runs);
}

// The accesses of one array a loop reads at its counter plus a constant, from MinOffset to MaxOffset: ArrayLoad loads
// the array, from a local or argument the loop leaves alone and the test ahead of it shows is not null.
internal sealed record ElementRun(CilInstruction ArrayLoad, int MinOffset, int MaxOffset);

// Instructions that push 1 where a test fails, and the deepest the evaluation stack goes while they run.
internal sealed record ElementRangeTest(ImmutableArray<CilInstruction> Failure, int Stack);

// The counter's range (ByRefLoopCondition) holds every value the accesses' loads of it see, from lowest to highest, where
// the condition's own Failure does not hold on entry: so each run's indices lie in its array where lowest + MinOffset is
// not negative and highest + MaxOffset is below the array's length. One test of lowest plus the smallest MinOffset
// covers every run's, and each run's upper test reads highest + MaxOffset + 1 > length. The bases push ints, computed as
// the loop computes them; the sums and comparisons are longs, exact for any int base and an offset within
// CountedElementAccessFinder's bounds, so a sum that would wrap an int fails as it should. Where the counter starts at a
// constant (initial) on every entry, a base's load of it is that constant: an inner loop's range tested ahead of the
// loop holding it. Each failure is or-ed into one value, so the test branches once.
internal sealed class ElementRangeTestWriter : IElementRangeTestWriter
{
    public ElementRangeTest Write(ByRefLoopCondition range, int? initial, IReadOnlyList<ElementRun> runs)
    {
        ArgumentNullException.ThrowIfNull(range);
        ArgumentNullException.ThrowIfNull(runs);
        if (runs.Count == 0) throw new ArgumentException("A range test covers at least one run.", nameof(runs));
        var list = ImmutableArray.CreateBuilder<CilInstruction>();
        var depth = 0;
        var deepest = 0;
        var pushed = 0;
        void Add(CilOperation operation, CilOperand operand)
        {
            list.Add(new CilInstruction(0, 1, operation, operand));
            depth += Effect(operation);
            deepest = Math.Max(deepest, depth);
        }
        void Copy(ImmutableArray<CilInstruction> expression)
        {
            foreach (var instruction in expression)
            {
                if (initial is { } start && instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } &&
                    local == range.Counter)
                {
                    Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(start));
                }
                else
                {
                    Add(instruction.Operation, instruction.Operand);
                }
            }
        }
        // Each failure after the first is or-ed into the ones before it.
        void Failed()
        {
            if (++pushed > 1) Add(CilOperation.BitwiseOr, new CilOperand.None());
        }
        void Sum(ImmutableArray<CilInstruction> expression, long offset)
        {
            Copy(expression);
            Add(CilOperation.ConvertInt64, new CilOperand.None());
            if (offset == 0) return;
            Add(CilOperation.LoadInt64, new CilOperand.ConstantI8(offset));
            Add(CilOperation.Add, new CilOperand.None());
        }

        if (!range.Failure.IsEmpty)
        {
            Copy(range.Failure);
            Failed();
        }
        // lowest + MinOffset < 0 fails, for the smallest MinOffset of all the runs.
        var smallest = int.MaxValue;
        foreach (var run in runs) smallest = Math.Min(smallest, run.MinOffset);
        Sum(range.LowestBase, (long)range.LowestOffset + smallest);
        Add(CilOperation.LoadInt64, new CilOperand.ConstantI8(0));
        Add(CilOperation.CompareLessThanSigned, new CilOperand.None());
        Failed();
        foreach (var run in runs)
        {
            // highest + MaxOffset + 1 > length fails.
            Sum(range.HighestBase, (long)range.HighestOffset + run.MaxOffset + 1);
            Add(run.ArrayLoad.Operation, run.ArrayLoad.Operand);
            Add(CilOperation.LoadArrayLength, new CilOperand.None());
            Add(CilOperation.ConvertInt64, new CilOperand.None());
            Add(CilOperation.CompareGreaterThanSigned, new CilOperand.None());
            Failed();
        }
        return new ElementRangeTest(list.ToImmutable(), deepest);
    }

    // What an instruction of a test does to the stack's depth: the bases and failures hold only what the planner admits
    // (constants, loads of locals and arguments, array lengths, conversions, adds and subtracts) and the comparisons.
    private static int Effect(CilOperation operation) => operation switch
    {
        CilOperation.Nop or CilOperation.LoadArrayLength or CilOperation.ConvertInt32 or CilOperation.ConvertInt64 or
            CilOperation.ConvertNativeInt => 0,
        CilOperation.LoadInt32 or CilOperation.LoadInt64 or CilOperation.LoadLocal or CilOperation.LoadArgument => 1,
        CilOperation.Add or CilOperation.Subtract or CilOperation.BitwiseOr or CilOperation.CompareLessThanSigned or
            CilOperation.CompareGreaterThanSigned => -1,
        _ => throw new InvalidOperationException($"A range test holds no {operation}."),
    };
}
