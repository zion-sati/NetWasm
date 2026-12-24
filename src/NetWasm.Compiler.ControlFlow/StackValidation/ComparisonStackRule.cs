// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Comparisons, and branches on a comparison or a condition.
internal sealed class ComparisonStackRule : IInstructionStackRule
{
    private const StackKinds Conditions = StackKinds.Integer | StackKinds.ManagedReference | StackKinds.ManagedAddress;

    public ImmutableArray<CilOperation> Operations { get; } =
    [
        CilOperation.CompareEqual, CilOperation.CompareGreaterThanSigned, CilOperation.CompareGreaterThanUnsigned,
        CilOperation.CompareLessThanSigned, CilOperation.CompareLessThanUnsigned, CilOperation.BranchIfEqual,
        CilOperation.BranchIfNotEqual, CilOperation.BranchIfGreaterThanSigned, CilOperation.BranchIfGreaterThanUnsigned,
        CilOperation.BranchIfGreaterThanOrEqualSigned, CilOperation.BranchIfGreaterThanOrEqualUnsigned,
        CilOperation.BranchIfLessThanSigned, CilOperation.BranchIfLessThanUnsigned,
        CilOperation.BranchIfLessThanOrEqualSigned, CilOperation.BranchIfLessThanOrEqualUnsigned,
        CilOperation.BranchIfTrue, CilOperation.BranchIfFalse,
    ];

    public void Apply(EvaluationStack stack)
    {
        switch (stack.Instruction.Operation)
        {
            case CilOperation.BranchIfTrue:
            case CilOperation.BranchIfFalse:
                stack.Pop(Conditions, "branch condition is not an integer or reference");
                return;
            case CilOperation.CompareEqual:
            case CilOperation.CompareGreaterThanUnsigned:
                PopPair(stack, objects: true);
                stack.Push(CliValueKind.I4);
                return;
            case CilOperation.CompareGreaterThanSigned:
            case CilOperation.CompareLessThanSigned:
            case CilOperation.CompareLessThanUnsigned:
                PopPair(stack, objects: false);
                stack.Push(CliValueKind.I4);
                return;
            case CilOperation.BranchIfEqual:
            case CilOperation.BranchIfNotEqual:
                PopPair(stack, objects: true);
                return;
            default:
                PopPair(stack, objects: false);
                return;
        }
    }

    // ECMA-335 Table III.4: numbers that combine in arithmetic (an int32 with a native int, a float with a float),
    // an address with an address or a native int, and for equality and cgt.un (a reference against null) two object
    // references. A number that is not of the kind the pair combines to (an int32 beside a native int, a float32 beside
    // a float64) is recorded, so the rewrite converts it and later passes see operands of one kind.
    private static void PopPair(EvaluationStack stack, bool objects)
    {
        var right = stack.Pop();
        var left = stack.Pop();
        if ((left, right) is (CliValueKind.ManagedAddress, CliValueKind.ManagedAddress or CliValueKind.NativeInt) or
                (CliValueKind.NativeInt, CliValueKind.ManagedAddress) ||
            objects && (left, right) is (CliValueKind.ManagedReference, CliValueKind.ManagedReference))
        {
            return;
        }
        if (!StackKinds.Numeric.Holds(left) || !StackKinds.Numeric.Holds(right) ||
            StackKindTables.Combine(left, right) is not { } combined)
        {
            throw stack.Invalid($"comparison operands are incompatible: {left} and {right}");
        }
        if (left != combined) stack.Coerce(stack.Count, left, combined);
        if (right != combined) stack.Coerce(stack.Count + 1, right, combined);
    }
}
