// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// Takes only the very kind expected.
internal sealed class ExactValues : IExpectedValuePopper
{
    public void Pop(EvaluationStack stack, CliValueKind expected)
    {
        var actual = stack.Pop();
        if (actual != expected) throw stack.Invalid($"{actual} is not {expected}");
    }
}

// Takes only the very kind expected, told apart from an operand by its message.
internal sealed class ExactStores : ICoercedValuePopper
{
    public void Pop(EvaluationStack stack, CliValueKind expected)
    {
        var actual = stack.Pop();
        if (actual != expected) throw stack.Invalid($"{actual} does not coerce to {expected}");
    }
}

// Takes one value for each parameter, whatever it is, and writes down the parameters.
internal sealed class CountedArguments : IArgumentPopper
{
    public string Taken { get; private set; } = "";

    public void Pop(EvaluationStack stack, ImmutableArray<CliValueKind> parameterTypes)
    {
        foreach (var parameter in parameterTypes)
        {
            Taken += parameter;
            stack.Pop();
        }
    }
}

// Takes numbers without looking at them; what is left tells which was asked: one integer an int32, a pair of numbers a
// float32 and a pair of integers an int64.
internal sealed class AnyInteger : IIntegerPopper
{
    public CliValueKind Pop(EvaluationStack stack)
    {
        stack.Pop();
        return CliValueKind.I4;
    }
}

internal sealed class AnyNumbers : INumericPairPopper
{
    public CliValueKind Pop(EvaluationStack stack)
    {
        stack.Pop();
        stack.Pop();
        return CliValueKind.F4;
    }
}

internal sealed class AnyIntegers : IIntegerPairPopper
{
    public CliValueKind Pop(EvaluationStack stack)
    {
        stack.Pop();
        stack.Pop();
        return CliValueKind.I8;
    }
}
