// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Shifts of an integer: ECMA-335 Table III.6.
internal sealed class ShiftStackRule(IIntegerPopper integers) : IInstructionStackRule
{
    private readonly IIntegerPopper _integers = integers ?? throw new ArgumentNullException(nameof(integers));

    public ImmutableArray<CilOperation> Operations { get; } =
    [
        CilOperation.ShiftLeft, CilOperation.ShiftRightSigned, CilOperation.ShiftRightUnsigned,
    ];

    public void Apply(EvaluationStack stack)
    {
        var count = _integers.Pop(stack);
        if (!StackKinds.AddressOffset.Holds(count))
        {
            throw stack.Invalid("shift count requires an int32 or native integer");
        }
        // A native int count narrows to the int32 every shift takes; a count past the value's width is unspecified.
        if (count == CliValueKind.NativeInt)
        {
            stack.Coerce(stack.Count, count, CliValueKind.I4);
        }
        stack.Push(_integers.Pop(stack));
    }
}
