// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

internal sealed class NumericPairPopper : INumericPairPopper
{
    private const string NotNumeric = "operation requires a numeric operand";

    public CliValueKind Pop(EvaluationStack stack)
    {
        var right = stack.Pop(StackKinds.Numeric, NotNumeric);
        var left = stack.Pop(StackKinds.Numeric, NotNumeric);
        var combined = StackKindTables.Combine(left, right) ??
            throw stack.Invalid($"numeric operands are incompatible: {left} and {right}");
        // Arithmetic widens an int32 beside a native int itself (Roslyn's `nint + 1` is ldc.i4.1; add); only a float32
        // beside a float64 is converted.
        if (combined == CliValueKind.F8)
        {
            if (left != combined) stack.Coerce(stack.Count, left, combined);
            if (right != combined) stack.Coerce(stack.Count + 1, right, combined);
        }
        return combined;
    }
}
