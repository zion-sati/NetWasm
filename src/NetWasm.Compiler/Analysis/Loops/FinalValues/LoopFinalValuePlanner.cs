// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops.FinalValues;

// The loop goes on while its counter is below its bound and rises by one, is above it and falls by one, or differs from
// it and moves by one either way: each time the counter ends at the bound, and the iterations are the distance between
// them, which 32 bits hold exactly. An inclusive test can go on forever, so it has no count here. Every other value read
// after the loop must be one an iteration adds to, by a multiple of the counter and values the loop does not change.
internal sealed class LoopFinalValuePlanner(
    ILoopExitTestReader tests, ISlotAccessReader slots, ILoopEntryConstantReader entryConstants) : ILoopFinalValuePlanner
{
    private static readonly CilInstruction Zero = new(-1, -1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0));

    private readonly ILoopExitTestReader _tests = tests ?? throw new ArgumentNullException(nameof(tests));
    private readonly ISlotAccessReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly ILoopEntryConstantReader _entryConstants =
        entryConstants ?? throw new ArgumentNullException(nameof(entryConstants));

    public LoopFinalValues? Plan(LoopMethod method, NaturalLoop loop, LoopIteration iteration, Func<Slot, bool> readAfter)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(loop);
        ArgumentNullException.ThrowIfNull(iteration);
        ArgumentNullException.ThrowIfNull(readAfter);
        var instructions = method.Body.Instructions;
        if (_tests.Read(method, loop.Blocks, loop.Header) is not { } test ||
            _slots.Read(instructions[test.Left]) is not { } left ||
            !iteration.Stored.TryGetValue(left.Slot, out var next) ||
            Step(left.Slot, next) is not { } step)
        {
            return null;
        }
        CilOperation? goes = (test.Relation, step, test.Unsigned) switch
        {
            (ComparisonRelation.Less, 1, false) => CilOperation.CompareLessThanSigned,
            (ComparisonRelation.Less, 1, true) => CilOperation.CompareLessThanUnsigned,
            (ComparisonRelation.Greater, -1, false) => CilOperation.CompareGreaterThanSigned,
            (ComparisonRelation.Greater, -1, true) => CilOperation.CompareGreaterThanUnsigned,
            _ => null,
        };
        if (goes is null && test.Relation != ComparisonRelation.NotEqual) return null;
        var bound = test.Right is { } right ? instructions[right] : Zero;
        if (bound.Operation != CilOperation.LoadInt32 &&
            (_slots.Read(bound) is not { } limit || iteration.Stored.ContainsKey(limit.Slot)))
        {
            return null;
        }
        var sums = ImmutableArray.CreateBuilder<LoopSum>();
        foreach (var (slot, value) in iteration.Stored.OrderBy(static pair => pair.Key))
        {
            if (slot == left.Slot || !readAfter(slot)) continue;
            if (Sum(iteration, slot, left.Slot, value) is not { } sum) return null;
            sums.Add(sum);
        }
        return new(left.Slot, _entryConstants.Read(method, loop, left.Slot), step > 0, bound, goes, readAfter(left.Slot), sums.ToImmutable());
    }

    private static int? Step(Slot counter, LinearForm next) =>
        next is { Coefficients.Count: 1, Constant: 1 or -1 } && next.CoefficientOf(counter) == 1 ? next.Constant : null;

    private static LoopSum? Sum(LoopIteration iteration, Slot slot, Slot counter, LinearForm value)
    {
        if (value.CoefficientOf(slot) != 1) return null;
        var perIteration = value with { Coefficients = value.Coefficients.Remove(slot).Remove(counter) };
        return perIteration.Coefficients.Keys.Any(iteration.Stored.ContainsKey)
            ? null
            : new(slot, value.CoefficientOf(counter), perIteration);
    }
}
