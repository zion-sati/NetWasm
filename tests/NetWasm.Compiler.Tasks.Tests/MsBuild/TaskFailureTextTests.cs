// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Tasks.MsBuild;

namespace NetWasm.Compiler.Tasks.Tests.MsBuild;

public sealed class TaskFailureTextTests
{
    [Fact]
    public void ARejectedInputIsItsMessage() =>
        Assert.Equal(
            "NetWasmOptimization must be None, O0, O1, O2, O3, Os or Oz.",
            TaskFailureText.Describe(Thrown(() => FinalWasmOptimizationParser.Parse("O9"))));

    [Fact]
    public void AnUnexpectedExceptionIsCarriedWhole()
    {
        var text = TaskFailureText.Describe(Thrown(() => throw new InvalidOperationException("defect")));

        Assert.StartsWith("System.InvalidOperationException: defect", text, StringComparison.Ordinal);
        Assert.Contains("   at ", text, StringComparison.Ordinal);
    }

    private static Exception Thrown(Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception)
        {
            return exception;
        }
        throw new InvalidOperationException("The action did not throw.");
    }
}
