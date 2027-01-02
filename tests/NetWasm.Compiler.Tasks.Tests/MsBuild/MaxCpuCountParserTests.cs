// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Tasks.MsBuild;

namespace NetWasm.Compiler.Tasks.Tests.MsBuild;

public sealed class MaxCpuCountParserTests
{
    [Theory]
    [InlineData("", null)]
    [InlineData(" ", null)]
    [InlineData("1", 1)]
    [InlineData("7", 7)]
    [InlineData("8", null)]
    [InlineData("2147483647", null)]
    public void LimitsOnlyBelowTheMachinesOwnCount(string value, int? expected) =>
        Assert.Equal(expected, MaxCpuCountParser.Parse(value, 8));

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("50%")]
    [InlineData("four")]
    [InlineData("2147483648")]
    [InlineData("4;X=1")]
    public void RejectsAnythingButACount(string value) =>
        Assert.Contains("NetWasmMaxCpuCount must be", Assert.Throws<InvalidTaskInputException>(
            () => MaxCpuCountParser.Parse(value, 8)).Message, StringComparison.Ordinal);
}
