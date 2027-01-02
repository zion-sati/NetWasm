// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Ranges;

internal sealed class RangeCalculator(IBranchDecider branches) : IRangeCalculator
{
    private readonly IBranchDecider _branches = branches ?? throw new ArgumentNullException(nameof(branches));

    // The range an arithmetic, bitwise, comparison or conversion instruction pushes, or null for one this does not
    // follow, which leaves its operands on the stack.
    public IntegerRange? Calculate(CilInstruction instruction, ImmutableList<RangeValue>.Builder stack, CliValueKind kind,
        ValidatedControlFlowGraph controlFlow)
    {
        if (IntegerRange.Of(kind) is not { } full) return null;
        var operation = instruction.Operation;
        if (operation is CilOperation.ConvertInt32 or CilOperation.ConvertInt64 or CilOperation.ConvertNumeric)
        {
            var conversion = instruction.Operand as CilOperand.NumericConversion;
            // An array's length is the one native integer that has a range.
            if (IntegerRange.Of(controlFlow.InstructionEntryStacks[instruction.Offset][^1]) is null &&
                controlFlow.InstructionEntryStacks[instruction.Offset][^1] != CliValueKind.NativeInt ||
                stack[^1].Range is null || conversion is { Native: true })
            {
                return null;
            }
            var value = RangeStacks.Pop(stack).Range!.Value;
            if (conversion is { SourceUnsigned: true } && value.Low < 0) return full;
            var target = conversion is null ? full : IntegerRangeArithmetic.Target(conversion);
            // A checked conversion throws for values outside its target, an unchecked one wraps them into it.
            var converted = value.Within(target) ? value
                : conversion is { Checked: true } ? value.Intersect(target) ?? target
                : target;
            return converted.Within(full) ? converted : full;
        }
        if (Comparing(operation) is { } branch)
        {
            // The comparison is what a branch on it would do, where the ranges settle that.
            var holds = _branches.Decide(branch, [stack[^2].Range, stack[^1].Range]);
            stack.RemoveRange(stack.Count - 2, 2);
            return holds switch { true => new(1, 1), false => new(0, 0), null => new(0, 1) };
        }
        if (operation is not (CilOperation.Add or CilOperation.Subtract or CilOperation.Multiply or
            CilOperation.AddChecked or CilOperation.SubtractChecked or CilOperation.MultiplyChecked or
            CilOperation.AddCheckedUnsigned or CilOperation.SubtractCheckedUnsigned or CilOperation.MultiplyCheckedUnsigned or
            CilOperation.Divide or CilOperation.DivideUnsigned or CilOperation.Remainder or CilOperation.RemainderUnsigned or
            CilOperation.BitwiseAnd or CilOperation.ShiftRightSigned or CilOperation.ShiftRightUnsigned))
        {
            return null;
        }
        var right = RangeStacks.Pop(stack).Range;
        var left = RangeStacks.Pop(stack).Range;
        if (left is not { } a || right is not { } b) return full;
        var unsigned = operation is CilOperation.DivideUnsigned or CilOperation.RemainderUnsigned or
            CilOperation.AddCheckedUnsigned or CilOperation.SubtractCheckedUnsigned or CilOperation.MultiplyCheckedUnsigned;
        if (unsigned && (a.Low < 0 || b.Low < 0)) return full;
        var bits = kind == CliValueKind.I4 ? 32 : 64;
        var result = operation switch
        {
            CilOperation.Divide or CilOperation.DivideUnsigned => IntegerRangeArithmetic.Quotient(a, b),
            CilOperation.Remainder or CilOperation.RemainderUnsigned => IntegerRangeArithmetic.Remainder(a, b),
            CilOperation.BitwiseAnd => a.Low >= 0 && b.Low >= 0 ? new(0, Int128.Min(a.High, b.High))
                : a.Low >= 0 ? new(0, a.High)
                : b.Low >= 0 ? new(0, b.High)
                : null,
            CilOperation.ShiftRightSigned => b.Low == b.High && b.Low >= 0 && b.Low < bits
                ? new(a.Low >> (int)b.Low, a.High >> (int)b.Low)
                : null,
            CilOperation.ShiftRightUnsigned => b.Low == b.High && b.Low >= 1 && b.Low < bits
                ? a.Low >= 0 ? new(a.Low >> (int)b.Low, a.High >> (int)b.Low) : new(0, (Int128.One << bits) - 1 >> (int)b.Low)
                : null,
            _ => IntegerRangeArithmetic.Exact(operation, a, b),
        };
        if (result is not { } exact) return full;
        // Checked arithmetic throws for results outside its range, signed or
        // unsigned; unchecked arithmetic that may wrap can leave any value.
        if (operation is CilOperation.AddChecked or CilOperation.SubtractChecked or CilOperation.MultiplyChecked or
            CilOperation.AddCheckedUnsigned or CilOperation.SubtractCheckedUnsigned or CilOperation.MultiplyCheckedUnsigned)
        {
            exact = exact.Intersect(unsigned ? new(0, (Int128.One << bits) - 1) : full) ?? full;
        }
        return exact.Within(full) ? exact : full;
    }

    private static CilOperation? Comparing(CilOperation operation) => operation switch
    {
        CilOperation.CompareEqual => CilOperation.BranchIfEqual,
        CilOperation.CompareGreaterThanSigned => CilOperation.BranchIfGreaterThanSigned,
        CilOperation.CompareGreaterThanUnsigned => CilOperation.BranchIfGreaterThanUnsigned,
        CilOperation.CompareLessThanSigned => CilOperation.BranchIfLessThanSigned,
        CilOperation.CompareLessThanUnsigned => CilOperation.BranchIfLessThanUnsigned,
        _ => null,
    };
}
