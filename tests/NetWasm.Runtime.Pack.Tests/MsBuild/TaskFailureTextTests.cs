// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using NetWasm.Runtime.Pack.Materialization;
using NetWasm.Runtime.Pack.MsBuild;

namespace NetWasm.Runtime.Pack.Tests.MsBuild;

public sealed class TaskFailureTextTests
{
    [Fact]
    public void ARejectedInputOrAFailedToolIsItsMessage()
    {
        Assert.Equal("rejected", TaskFailureText.Describe(new InvalidTaskInputException("rejected")));
        Assert.Equal("tool failed", TaskFailureText.Describe(new RuntimeToolFailureException("tool failed")));
    }

    [Fact]
    public void ARejectedInputKeepsTheExceptionThatCausedIt() =>
        Assert.Equal(
            "The requested NetWasm memory layout is too large. System.OverflowException: overflow",
            TaskFailureText.Describe(new InvalidTaskInputException(
                "The requested NetWasm memory layout is too large.", new OverflowException("overflow"))));

    [Fact]
    public void AnUnexpectedExceptionIsCarriedWhole()
    {
        Exception thrown;
        try
        {
            throw new InvalidOperationException("defect");
        }
        catch (Exception exception)
        {
            thrown = exception;
        }

        var text = TaskFailureText.Describe(thrown);

        Assert.StartsWith("System.InvalidOperationException: defect", text, StringComparison.Ordinal);
        Assert.Contains("   at ", text, StringComparison.Ordinal);
    }
}
