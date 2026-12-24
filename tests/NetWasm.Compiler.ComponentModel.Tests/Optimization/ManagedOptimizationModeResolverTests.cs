// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Optimization;

namespace NetWasm.Compiler.ComponentModel.Tests.Optimization;

public sealed class ManagedOptimizationModeResolverTests
{
    [Theory]
    [InlineData(FinalWasmOptimization.None, ManagedOptimizationMode.Development)]
    [InlineData(FinalWasmOptimization.O0, ManagedOptimizationMode.Development)]
    [InlineData(FinalWasmOptimization.O1, ManagedOptimizationMode.Speed)]
    [InlineData(FinalWasmOptimization.O2, ManagedOptimizationMode.Speed)]
    [InlineData(FinalWasmOptimization.O3, ManagedOptimizationMode.Speed)]
    [InlineData(FinalWasmOptimization.Os, ManagedOptimizationMode.Size)]
    [InlineData(FinalWasmOptimization.Oz, ManagedOptimizationMode.Size)]
    public void EachLevelPicksTheCompilersMode(FinalWasmOptimization level, ManagedOptimizationMode mode) =>
        Assert.Equal(mode, new ManagedOptimizationModeResolver().Resolve(level));

    [Fact]
    public void AnUndefinedLevelIsRejected() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ManagedOptimizationModeResolver().Resolve((FinalWasmOptimization)255));
}
