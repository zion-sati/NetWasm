// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

/// <summary>
/// Finds the br_ifs to a target that can only trap (<see cref="WasmTrapTargets"/>) whose condition is an i32.or of
/// checks, nested ones included, and plans a br_if of its own for each check. Checks the innermost loop never changes
/// (<see cref="WasmLoopVariance"/>) stay joined.
/// </summary>
/// <remarks>
/// An or splits where one of its operands is a comparison, or an or that splits: the engine tests an or of plain values
/// in the instructions two branches would take. Its second operand must change nothing, since the first branch now skips
/// it where the first check already failed. An or whose operands both keep one result for the whole innermost loop is
/// computed once before the loop, and one test of its result replaces a comparison for each check in every iteration.
/// </remarks>
public sealed class WasmTrapBranchSplitPlanner : IWasmTrapBranchSplitPlanner
{
    private const byte Block = 0x02;
    private const byte Loop = 0x03;
    private const byte If = 0x04;
    private const byte Try = 0x06;
    private const byte End = 0x0B;
    private const byte BrIf = 0x0D;
    private const byte Delegate = 0x18;
    private const byte TryTable = 0x1F;
    private const byte LocalTee = 0x22;
    private const byte I32Or = 0x72;

    public IReadOnlyList<WasmBodyEdit> Plan(byte[] coreModule, IReadOnlyList<WasmBodyInstruction> instructions)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        ArgumentNullException.ThrowIfNull(instructions);
        var edits = new List<WasmBodyEdit>();
        var traps = new Lazy<WasmTrapTargets>(() => WasmTrapTargets.Of(instructions));
        var variance = new Lazy<WasmLoopVariance>(() => WasmLoopVariance.Of(coreModule, instructions));
        var open = new List<int>();
        var stack = new List<Operand>();
        for (var index = 0; index < instructions.Count; index++)
        {
            var instruction = instructions[index];
            if (WasmStraightLineEffects.TryGet(instruction.Opcode, out var pops, out var pushes))
            {
                var result = Run(stack, instruction, index, pops);
                if (pushes > 0) stack.Add(result);
                continue;
            }
            switch (instruction.Opcode)
            {
                case Block or Loop or If or Try or TryTable:
                    open.Add(index);
                    break;
                case End or Delegate when open.Count > 0:
                    open.RemoveAt(open.Count - 1);
                    break;
                case BrIf when stack.Count > 0 && stack[^1] is { Checks: { } checks } condition && condition.End == instruction.Offset:
                    var at = instruction.Offset + 1;
                    var label = WasmMergeRead.Unsigned(coreModule, ref at);
                    if (label < (uint)open.Count && traps.Value.OnlyTraps(open[open.Count - 1 - (int)label]))
                    {
                        var loop = open.FindLastIndex(at => instructions[at].Opcode == Loop);
                        // Outside a loop, everything runs once and nothing is moved.
                        var varying = loop < 0 ? null : variance.Value.Varying(open[loop], condition.First, index);
                        Split(checks, varying, coreModule[instruction.Offset..instruction.Next], edits);
                    }
                    break;
            }
            // A value computed across a call, a branch or a block is not followed.
            stack.Clear();
        }
        return edits;
    }

    // The value a straight-line instruction leaves: its code runs from the start of the first operand it pops, when each
    // operand's code ends where the next one's starts.
    private static Operand Run(List<Operand> stack, WasmBodyInstruction instruction, int index, int pops)
    {
        var start = instruction.Offset;
        var from = index;
        // The other instructions that change something leave no value, so none is part of an operand.
        var changes = instruction.Opcode == LocalTee;
        Operand? second = null;
        Operand? first = null;
        for (var pop = 0; pop < pops; pop++)
        {
            if (stack.Count == 0)
            {
                start = -1;
                break;
            }
            var operand = stack[^1];
            stack.RemoveAt(stack.Count - 1);
            start = operand.End == start ? operand.Start : -1;
            from = operand.First;
            changes |= operand.Changes;
            (second, first) = (first, operand);
        }
        var checks = instruction.Opcode == I32Or && start >= 0 && first is { } left && second is { Changes: false } right &&
            (left.IsCheck || right.IsCheck)
                ? new JoinedChecks(left.Checks, right.Checks, right.Start, instruction.Offset, from, index)
                : null;
        return new(start, instruction.Next, from, changes, IsComparison(instruction.Opcode), checks);
    }

    // Each or of the joined checks goes, and a branch like the one at its end comes before the or's second operand; an or
    // with none of the varying instructions, where they are given, stays.
    private static void Split(JoinedChecks joined, List<int>? varying, byte[] branch, List<WasmBodyEdit> edits)
    {
        var from = edits.Count;
        var pending = new Stack<JoinedChecks>([joined]);
        while (pending.TryPop(out var or))
        {
            if (varying is not null && !Holds(varying, or.First, or.Index)) continue;
            edits.Add(new(or.Second, 0, branch));
            edits.Add(new(or.At, 1, []));
            if (or.Left is { } left) pending.Push(left);
            if (or.Right is { } right) pending.Push(right);
        }
        edits.Sort(from, edits.Count - from, Comparer<WasmBodyEdit>.Create(static (x, y) => x.Offset.CompareTo(y.Offset)));
    }

    // Whether one of the ascending indices lies from first up to end.
    private static bool Holds(List<int> indices, int first, int end)
    {
        var next = indices.BinarySearch(first);
        if (next < 0) next = ~next;
        return next < indices.Count && indices[next] < end;
    }

    private static bool IsComparison(byte opcode) => opcode is >= 0x45 and <= 0x66;

    // A value on the stack: the straight-line code that computes it, from Start (-1 when it was not followed) to End,
    // the index of its first instruction, whether that code changes a local, and the checks it joins when it is an or
    // that splits.
    private sealed record Operand(int Start, int End, int First, bool Changes, bool Comparison, JoinedChecks? Checks)
    {
        public bool IsCheck => Comparison || Checks is not null;
    }

    // An or at At whose second operand starts at Second, its operands where they are ors that split, and the indices of
    // its code's first instruction and of the or itself.
    private sealed record JoinedChecks(JoinedChecks? Left, JoinedChecks? Right, int Second, int At, int First, int Index);
}
