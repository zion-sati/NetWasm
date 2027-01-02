// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

internal sealed class CoercedValuePopper(IExpectedValuePopper values) : ICoercedValuePopper
{
    private readonly IExpectedValuePopper _values = values ?? throw new ArgumentNullException(nameof(values));

    public void Pop(EvaluationStack stack, CliValueKind expected)
    {
        var actual = stack.Peek();
        if ((expected, actual) is (CliValueKind.I4, CliValueKind.NativeInt) or (CliValueKind.NativeInt, CliValueKind.I4) or
            (CliValueKind.F4, CliValueKind.F8) or (CliValueKind.F8, CliValueKind.F4))
        {
            stack.Pop();
            stack.Coerce(stack.Count, actual, expected);
            return;
        }
        _values.Pop(stack, expected);
    }
}
