// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The comparison that leaves a conditional branch's condition as an int32, whether that is true when the branch is
// taken, and how many values the branch consumes.
internal sealed record BranchCondition(
    ImmutableArray<(CilOperation Operation, CilOperand Operand)> Instructions, bool TakenWhenTrue, int Operands)
{
    // The condition of a forward conditional branch (IsForward), whose entry stack holds its operands.
    public static BranchCondition? Of(CilOperation branch, ImmutableArray<CliValueKind> entry)
    {
        if (branch is CilOperation.BranchIfTrue or CilOperation.BranchIfFalse)
        {
            var whenTrue = branch == CilOperation.BranchIfTrue;
            return entry[^1] switch
            {
                CliValueKind.I4 => new([], whenTrue, 1),
                // A wider value is compared with zero, which is true when brfalse would branch.
                CliValueKind.I8 => new(
                    [(CilOperation.LoadInt64, new CilOperand.ConstantI8(0)), (CilOperation.CompareEqual, new CilOperand.None())],
                    !whenTrue, 1),
                CliValueKind.NativeInt => new(
                    [(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), (CilOperation.ConvertNativeInt, new CilOperand.None()),
                        (CilOperation.CompareEqual, new CilOperand.None())],
                    !whenTrue, 1),
                _ => null,
            };
        }
        var (left, right) = (entry[^2], entry[^1]);
        // Validated IL compares an int32 or an int64 only with its own kind or (an int32) a native int, and a native
        // int also with a managed address.
        var integers = left is CliValueKind.I4 or CliValueKind.I8 or CliValueKind.NativeInt &&
            right is CliValueKind.I4 or CliValueKind.I8 or CliValueKind.NativeInt;
        var floats = left is CliValueKind.F4 or CliValueKind.F8 && left == right;
        if (!integers && !floats)
        {
            return null;
        }
        // For floating-point operands the unsigned forms are the unordered ones (ECMA-335 III.3), so a negated
        // ordered comparison is the unordered one and the reverse: bge branches unless a < b or either is NaN.
        var (compare, takenWhenTrue) = branch switch
        {
            CilOperation.BranchIfEqual => (CilOperation.CompareEqual, true),
            CilOperation.BranchIfNotEqual => (CilOperation.CompareEqual, false),
            CilOperation.BranchIfGreaterThanSigned => (CilOperation.CompareGreaterThanSigned, true),
            CilOperation.BranchIfGreaterThanUnsigned => (CilOperation.CompareGreaterThanUnsigned, true),
            CilOperation.BranchIfLessThanSigned => (CilOperation.CompareLessThanSigned, true),
            CilOperation.BranchIfLessThanUnsigned => (CilOperation.CompareLessThanUnsigned, true),
            CilOperation.BranchIfGreaterThanOrEqualSigned =>
                (floats ? CilOperation.CompareLessThanUnsigned : CilOperation.CompareLessThanSigned, false),
            CilOperation.BranchIfGreaterThanOrEqualUnsigned =>
                (floats ? CilOperation.CompareLessThanSigned : CilOperation.CompareLessThanUnsigned, false),
            CilOperation.BranchIfLessThanOrEqualSigned =>
                (floats ? CilOperation.CompareGreaterThanUnsigned : CilOperation.CompareGreaterThanSigned, false),
            // ble.un, the last of the ten.
            _ => (floats ? CilOperation.CompareGreaterThanSigned : CilOperation.CompareGreaterThanUnsigned, false),
        };
        return new([(compare, new CilOperand.None())], takenWhenTrue, 2);
    }

    // Whether the instruction is a conditional branch to a later one.
    public static bool IsForward(CilInstruction instruction) =>
        instruction.Operation is CilOperation.BranchIfTrue or CilOperation.BranchIfFalse or CilOperation.BranchIfEqual or
            CilOperation.BranchIfNotEqual or CilOperation.BranchIfGreaterThanSigned or CilOperation.BranchIfGreaterThanUnsigned or
            CilOperation.BranchIfGreaterThanOrEqualSigned or CilOperation.BranchIfGreaterThanOrEqualUnsigned or
            CilOperation.BranchIfLessThanSigned or CilOperation.BranchIfLessThanUnsigned or
            CilOperation.BranchIfLessThanOrEqualSigned or CilOperation.BranchIfLessThanOrEqualUnsigned &&
        instruction.Operand is CilOperand.BranchTarget target && target.Offset > instruction.Offset;

    public static int CountForward(CilMethodBody body) =>
        body.Instructions.Count(IsForward);
}
