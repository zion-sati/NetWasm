// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Sums and differences, which may be of addresses: ECMA-335 Table III.2, and Table III.7 for the unsigned checked forms.
internal sealed class AdditiveStackRule(INumericPairPopper numbers, IIntegerPairPopper integers) : IInstructionStackRule
{
    private readonly INumericPairPopper _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));
    private readonly IIntegerPairPopper _integers = integers ?? throw new ArgumentNullException(nameof(integers));

    public ImmutableArray<CilOperation> Operations { get; } =
    [
        CilOperation.Add, CilOperation.Subtract, CilOperation.AddCheckedUnsigned, CilOperation.SubtractCheckedUnsigned,
    ];

    public void Apply(EvaluationStack stack)
    {
        var operation = stack.Instruction.Operation;
        var sum = operation is CilOperation.Add or CilOperation.AddCheckedUnsigned;
        var right = stack.Pop();
        var left = stack.Pop();
        if ((sum ? Sum(left, right) : Difference(left, right)) is { } address)
        {
            stack.Push(address);
            return;
        }
        stack.Push(left);
        stack.Push(right);
        // The checked forms widen an int32 beside a native int as the check's signedness does, zero-extended for the
        // unsigned ones as desktop's JIT widens it: their emitter does that, so no coercion is recorded for it.
        stack.Push(operation is CilOperation.Add or CilOperation.Subtract ? _numbers.Pop(stack) : _integers.Pop(stack));
    }

    // An address offset by an int32 or a native int, in either order.
    private static CliValueKind? Sum(CliValueKind left, CliValueKind right) =>
        left == CliValueKind.ManagedAddress && StackKinds.AddressOffset.Holds(right) ||
        right == CliValueKind.ManagedAddress && StackKinds.AddressOffset.Holds(left)
            ? CliValueKind.ManagedAddress
            : null;

    // An address less an int32 or a native int, or less an address.
    private static CliValueKind? Difference(CliValueKind left, CliValueKind right) =>
        left != CliValueKind.ManagedAddress ? null
            : StackKinds.AddressOffset.Holds(right) ? CliValueKind.ManagedAddress
            : right == CliValueKind.ManagedAddress ? CliValueKind.NativeInt
            : null;
}
