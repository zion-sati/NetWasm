// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

internal sealed class ExpectedValuePopper(
    IStackTypeCompatibilityValidator compatibility) : IExpectedValuePopper
{
    private readonly IStackTypeCompatibilityValidator _compatibility = compatibility ?? throw new ArgumentNullException(nameof(compatibility));

    public void Pop(EvaluationStack stack, CliValueKind expected)
    {
        var actual = stack.Pop();
        if (!_compatibility.Accepts(expected, actual))
        {
            throw stack.Invalid($"evaluation stack type mismatch: expected {expected}, found {actual}");
        }
    }
}
