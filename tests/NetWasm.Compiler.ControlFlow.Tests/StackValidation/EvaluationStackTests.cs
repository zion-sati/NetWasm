// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// The stack a block's instructions run on.
public sealed class EvaluationStackTests
{
    [Fact]
    public void TakesTheLastValuePushed() =>
        Assert.Equal("I4 F8", Run(stack =>
        {
            stack.Push(CliValueKind.F8);
            stack.Push(CliValueKind.I8);
            Assert.Equal((3, CliValueKind.I8), (stack.Count, stack.Peek()));
            Assert.Equal(CliValueKind.I8, stack.Pop());
        }, "I4"));

    [Fact]
    public void AnEmptyStackHasNothingToTake()
    {
        Assert.Equal("invalid: evaluation stack underflow", Run(stack => stack.Pop(), ""));
        Assert.Equal("invalid: evaluation stack underflow", Run(stack => stack.Peek(), ""));
    }

    [Fact]
    public void TakesAValueOfTheKindsOnly()
    {
        Assert.Equal("", Run(stack => Assert.Equal(CliValueKind.F4, stack.Pop(StackKinds.Floating, "no float")), "F4"));
        Assert.Equal("invalid: no float", Run(stack => stack.Pop(StackKinds.Floating, "no float"), "I4"));
    }

    [Fact]
    public void ClearsAndRecordsCoercionsOfTheInstruction()
    {
        var coercions = new List<ImplicitCoercion>();
        var body = Body(CliValueKind.Void, 1, [], I(0, CilOperation.Nop), I(1, CilOperation.Nop));
        var stack = new EvaluationStack(body, body.Instructions[0], [CliValueKind.I4], coercions) { Instruction = body.Instructions[1] };

        stack.Coerce(0, CliValueKind.I4, CliValueKind.NativeInt);
        stack.Clear();

        Assert.Same(body, stack.Body);
        Assert.Equal(0, stack.Count);
        Assert.Equal([new(1, 0, CliValueKind.I4, CliValueKind.NativeInt)], coercions);
        Assert.Equal(("why", "Run", 1), (stack.Invalid("why").Diagnostic.Message, stack.Invalid("why").Diagnostic.Method, stack.Invalid("why").Diagnostic.IlOffset));
    }
}
