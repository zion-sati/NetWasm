// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Arithmetic and bitwise operations on numbers alone: ECMA-335 Tables III.2, III.3, III.5 and III.7.
internal sealed class ArithmeticStackRule(
    INumericPairPopper numbers,
    IIntegerPairPopper integerPairs,
    IIntegerPopper integers) : IInstructionStackRule
{
    private readonly INumericPairPopper _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));
    private readonly IIntegerPairPopper _integerPairs = integerPairs ?? throw new ArgumentNullException(nameof(integerPairs));
    private readonly IIntegerPopper _integers = integers ?? throw new ArgumentNullException(nameof(integers));

    public ImmutableArray<CilOperation> Operations { get; } =
    [
        CilOperation.Multiply, CilOperation.Divide, CilOperation.Remainder, CilOperation.DivideUnsigned,
        CilOperation.RemainderUnsigned, CilOperation.AddChecked, CilOperation.SubtractChecked,
        CilOperation.MultiplyChecked, CilOperation.MultiplyCheckedUnsigned, CilOperation.BitwiseAnd,
        CilOperation.BitwiseOr, CilOperation.BitwiseXor, CilOperation.Negate, CilOperation.OnesComplement,
    ];

    public void Apply(EvaluationStack stack) => stack.Push(stack.Instruction.Operation switch
    {
        CilOperation.Multiply or CilOperation.Divide or CilOperation.Remainder => _numbers.Pop(stack),
        CilOperation.Negate => stack.Pop(StackKinds.Numeric, "operation requires a numeric operand"),
        CilOperation.OnesComplement => _integers.Pop(stack),
        _ => _integerPairs.Pop(stack),
    });
}
