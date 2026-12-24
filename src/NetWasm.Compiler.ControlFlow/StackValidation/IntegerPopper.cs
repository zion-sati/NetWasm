// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

internal sealed class IntegerPopper : IIntegerPopper
{
    public CliValueKind Pop(EvaluationStack stack)
    {
        var value = stack.Pop(StackKinds.Numeric, "operation requires a numeric operand");
        return StackKinds.Integer.Holds(value) ? value : throw stack.Invalid("operation requires an integer operand");
    }
}
