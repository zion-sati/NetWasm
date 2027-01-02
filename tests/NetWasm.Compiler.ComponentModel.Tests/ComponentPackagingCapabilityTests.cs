// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Tests;

public sealed class ComponentPackagingCapabilityTests
{
    [Fact]
    public void AcceptsWasm32PreviewTwo()
    {
        new ComponentPackagingCapability().EnsureSupported(
            ComponentTarget.Wasm32Wasi03);
    }

    [Fact]
    public void ReportsExternalMemory64ComponentToolchainLimitation()
    {
        var exception = Assert.Throws<CompilerException>(() =>
            new ComponentPackagingCapability().EnsureSupported(
                ComponentTarget.Wasm64Wasi03));

        Assert.Equal(DiagnosticCode.ComponentToolchain, exception.Diagnostic.Code);
        Assert.Equal("NW1010", exception.Diagnostic.Id);
        Assert.Contains("cm32p2", exception.Diagnostic.Message);
        Assert.Contains("use wasm32 for component output",
            exception.Diagnostic.Message);
        Assert.Contains("emit a wasm64 core module",
            exception.Diagnostic.Message);
    }

    [Fact]
    public void RejectsUnknownTargetWidth()
    {
        var exception = Assert.Throws<CompilerException>(() =>
            new ComponentPackagingCapability().EnsureSupported(
                new ComponentTarget("wasm128", "0.3", "utf8")));

        Assert.Equal(DiagnosticCode.ComponentContract, exception.Diagnostic.Code);
        Assert.Contains("wasm128", exception.Diagnostic.Message);
    }

    [Fact]
    public void RejectsWasiVersionOtherThanZeroPointThree()
    {
        var exception = Assert.Throws<CompilerException>(() =>
            new ComponentPackagingCapability().EnsureSupported(
                new ComponentTarget("wasm32", "0.2", "utf8")));

        Assert.Equal(DiagnosticCode.ComponentContract, exception.Diagnostic.Code);
        Assert.Contains("only WASI 0.3", exception.Diagnostic.Message);
    }
}
