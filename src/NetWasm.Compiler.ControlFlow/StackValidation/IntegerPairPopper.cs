// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

internal sealed class IntegerPairPopper(INumericPairPopper numbers) : IIntegerPairPopper
{
    private readonly INumericPairPopper _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));

    public CliValueKind Pop(EvaluationStack stack)
    {
        var combined = _numbers.Pop(stack);
        return StackKinds.Integer.Holds(combined)
            ? combined
            : throw stack.Invalid("bitwise operation requires an integer operand");
    }
}
