// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using NetWasm.Runtime.Pack.Materialization;
using NetWasm.Runtime.Pack.Planning;

namespace NetWasm.Runtime.Pack.Tests.Materialization;

public sealed class RuntimeOptimizationPolicyResolverTests
{
    // Above O0 the merged module is optimized at the chosen level, so the runtime alone is not.
    [Theory]
    [InlineData(RuntimeWasmOptimization.None, null, false)]
    [InlineData(RuntimeWasmOptimization.O0, "-O0", false)]
    [InlineData(RuntimeWasmOptimization.O1, "-O1", true)]
    [InlineData(RuntimeWasmOptimization.O2, "-O1", true)]
    [InlineData(RuntimeWasmOptimization.O3, "-O1", true)]
    [InlineData(RuntimeWasmOptimization.Os, "-O1", false)]
    [InlineData(RuntimeWasmOptimization.Oz, "-O1", false)]
    public void ResolvesOptimizerFlagAndNativeCapability(
        RuntimeWasmOptimization optimization,
        string? flag,
        bool preferNativeSpeed)
    {
        var resolver = Assert.IsAssignableFrom<IRuntimeOptimizationPolicyResolver>(
            new RuntimeOptimizationPolicyResolver());

        var policy = resolver.Resolve(optimization);

        Assert.Equal(flag, policy.BinaryenFlag);
        Assert.Equal(preferNativeSpeed, policy.PreferNativeSpeed);
        Assert.Same(policy, resolver.Resolve(optimization));
    }

    [Fact]
    public void RejectsUndefinedPreset()
    {
        var resolver = Assert.IsAssignableFrom<IRuntimeOptimizationPolicyResolver>(
            new RuntimeOptimizationPolicyResolver());

        var exception = Assert.Throws<ArgumentOutOfRangeException>(() =>
            resolver.Resolve((RuntimeWasmOptimization)42));

        Assert.Equal("optimization", exception.ParamName);
    }
}
