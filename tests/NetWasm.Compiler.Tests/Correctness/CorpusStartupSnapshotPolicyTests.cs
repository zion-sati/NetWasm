// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;

namespace NetWasm.Compiler.Tests.Correctness;

public sealed class CorpusStartupSnapshotPolicyTests
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0, false)]
    [InlineData(FinalWasmOptimization.O1, true)]
    [InlineData(FinalWasmOptimization.O3, true)]
    [InlineData(FinalWasmOptimization.Oz, false)]
    public void FollowsTheProduct(FinalWasmOptimization optimization, bool expected) =>
        Assert.Equal(expected, new CorpusStartupSnapshotPolicy(new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver())).Uses(optimization));

    [Fact]
    public void RequiresTheSettings() => Assert.Throws<ArgumentNullException>(() => new CorpusStartupSnapshotPolicy(null!));
}
