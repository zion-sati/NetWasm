// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

internal sealed class ArrayLoopUnrollingPlanner(
    IArrayLoopInductionAnalyzer induction,
    IRuntimeIntrinsicRegistry intrinsics,
    IIntegerRangeAnalysis ranges,
    int expandedBodyBudget) : IArrayLoopUnrollingPlanner
{
    // A loop known to run fewer iterations than this stays as written: an unrolled copy of it would run once at
    // most, and the copy's guard, the remainder's and an accumulator for each of its lanes cost more than the
    // iterations they save. A sum of squared differences over rows it knows are under 8 wide ran a third slower
    // unrolled.
    internal const int MinimumTrips = 8;

    private readonly IArrayLoopInductionAnalyzer _induction = induction ??
        throw new ArgumentNullException(nameof(induction));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ??
        throw new ArgumentNullException(nameof(intrinsics));
    private readonly IIntegerRangeAnalysis _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));

    public ImmutableArray<ArrayLoopUnrollingPlan> Plan(ValidatedControlFlowGraph controlFlow)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentOutOfRangeException.ThrowIfNegative(expandedBodyBudget);
        var graph = controlFlow.Graph;
        var plans = new List<(ArrayLoopUnrollingPlan Plan, CilInstruction Compare, int Initial)>();
        foreach (var loop in _induction.Analyze(controlFlow))
        {
            // Unrolled guards test index + factor - 1, which assumes a plain index guard.
            if (loop.LoopBlocks.Count != 2 || loop.Lookahead != 0) continue;
            var guard = graph.GetBlock(loop.GuardBlock);
            var body = graph.GetBlock(loop.BodyEntryBlock);
            if (!controlFlow.EntryStacks[body.Index].IsEmpty) continue;
            var code = body.Instructions.Where(instruction => instruction.Operation != CilOperation.Nop).ToImmutableArray();
            if (code[^1].Operation == CilOperation.Branch) code = code.RemoveAt(code.Length - 1);
            if (code.Any(instruction => !IsNumericBodyInstruction(instruction))) continue;
            var payload = code[..^4];
            var indexReads = payload.Count(instruction => instruction.Operation == CilOperation.LoadLocal &&
                instruction.Operand is CilOperand.Index index && index.Value == loop.IndexLocal);
            var factor = ExpandedCost(4) <= expandedBodyBudget ? 4
                : ExpandedCost(2) <= expandedBodyBudget ? 2 : 1;
            if (factor == 1) continue;
            var entries = graph.Predecessors[guard.Index].Where(index => !loop.LoopBlocks.Contains(index))
                .Select(index => graph.GetBlock(index).Instructions[^1]).ToArray();
            // Do not redirect fallthrough, conditional or dispatcher entries.
            // CFG predecessors already prove the target of an unconditional branch.
            if (entries.Length == 0 || entries.Any(instruction => instruction.Operation != CilOperation.Branch)) continue;
            plans.Add((new(loop.IndexLocal, loop.ArrayLocal, guard.StartOffset,
                [.. entries.Select(instruction => instruction.Offset)], code, factor)
            {
                LengthLocal = loop.LengthLocal,
            }, guard.Instructions[^1], loop.Initial));

            long ExpandedCost(int count) => (long)payload.Length * count +
                2L * indexReads * (count - 1) + 4;
        }
        if (plans.Count == 0) return [];
        // The guard compares the index with the bound, which is on top where it branches.
        var stacks = _ranges.StacksAt(controlFlow, plans.Select(plan => plan.Compare.Offset).ToHashSet());
        return
        [
            .. plans
                .Select(plan => (plan.Plan, plan.Compare, plan.Initial, Bound: BoundAt(plan.Compare.Offset)))
                .Where(plan => !RunsFewerThan(MinimumTrips, plan.Bound, plan.Compare.Operation, plan.Initial))
                .Select(plan => plan.Plan with
                {
                    TestsBound = plan.Plan.ArrayLocal < 0 && plan.Bound.Low - (plan.Plan.Factor - 1) < int.MinValue,
                }),
        ];

        IntegerRange BoundAt(int compare) =>
            stacks.TryGetValue(compare, out var stack) && stack is [.., { } bound] ? bound : IntegerRange.Int32;
    }

    // Whether a loop from initial to a bound in this range runs fewer iterations than the count. An unsigned guard
    // reads a negative bound as a large one.
    private static bool RunsFewerThan(int count, IntegerRange bound, CilOperation guard, int initial) =>
        bound.High - initial < count &&
        (bound.Low >= 0 ||
         guard is not (CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfGreaterThanOrEqualUnsigned));

    private static readonly FrozenSet<CilOperation> NumericBodyOperations = new[]
    {
        CilOperation.LoadLocal, CilOperation.StoreLocal, CilOperation.LoadArgument,
        CilOperation.LoadInt32, CilOperation.LoadInt64, CilOperation.LoadFloat32, CilOperation.LoadFloat64,
        CilOperation.Duplicate, CilOperation.Pop,
        CilOperation.Add, CilOperation.Subtract, CilOperation.Multiply,
        CilOperation.BitwiseAnd, CilOperation.BitwiseOr, CilOperation.BitwiseXor,
        CilOperation.ShiftLeft, CilOperation.ShiftRightSigned, CilOperation.ShiftRightUnsigned,
        CilOperation.Negate, CilOperation.OnesComplement,
        CilOperation.AddChecked, CilOperation.AddCheckedUnsigned,
        CilOperation.SubtractChecked, CilOperation.SubtractCheckedUnsigned,
        CilOperation.MultiplyChecked, CilOperation.MultiplyCheckedUnsigned,
        CilOperation.Divide, CilOperation.DivideUnsigned, CilOperation.Remainder, CilOperation.RemainderUnsigned,
        CilOperation.LoadArrayLength, CilOperation.LoadArrayElement, CilOperation.StoreArrayElement,
        // A struct element's fields, read through its address.
        CilOperation.LoadArrayElementAddress, CilOperation.LoadField,
    }.ToFrozenSet();

    // A span element is read or written through the address Unsafe.Add
    // computes, which, as As and AsRef, reads and writes nothing itself.
    // InBoundsIndex marks an index a versioned loop's test covered and returns it.
    private bool IsNumericBodyInstruction(CilInstruction instruction) => instruction.Operation switch
    {
        >= CilOperation.ConvertInt32 and <= CilOperation.ConvertNumeric => true,
        CilOperation.LoadObject or CilOperation.StoreObject =>
            CilOperands.Type(instruction.Operand).Shape == CliTypeShape.Primitive,
        CilOperation.Call => _intrinsics.TryGetIntrinsic(CilOperands.MethodKey(instruction.Operand), out var intrinsic) &&
            intrinsic is RuntimeIntrinsic.UnsafeAdd or RuntimeIntrinsic.UnsafeAddByteOffset or RuntimeIntrinsic.UnsafeAs or
                RuntimeIntrinsic.UnsafeAsRef or RuntimeIntrinsic.UnsafeAsRefManaged or RuntimeIntrinsic.NonZeroAddress or
                RuntimeIntrinsic.InBoundsIndex,
        _ => NumericBodyOperations.Contains(instruction.Operation),
    };
}
