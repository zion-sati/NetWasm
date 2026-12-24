// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests;

public sealed class TestBashTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void UsesBareBashWhenNoPathIsConfigured(string? configured) =>
        Assert.Equal("bash", TestBash.Resolve(configured));

    [Theory]
    [InlineData(@"C:\Program Files\Git\bin\bash.exe")]
    [InlineData("/usr/bin/bash")]
    public void UsesTheConfiguredPath(string configured) =>
        Assert.Equal(configured, TestBash.Resolve(configured));

    [Fact]
    public void ReadsTheRepositorysVariableName() =>
        Assert.Equal("NETWASM_BASH_PATH", TestBash.EnvironmentVariable);
}
