// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

public sealed class StartupSnapshotSelectorTests
{
    private readonly StartupSnapshotSelector _selector = new();

    [Theory]
    [InlineData(StartupSnapshotPolicy.Disabled, 100_000, false)]
    [InlineData(StartupSnapshotPolicy.WorthwhileRuntimeSetup, 149, false)]
    [InlineData(StartupSnapshotPolicy.WorthwhileRuntimeSetup, 150, true)]
    [InlineData(StartupSnapshotPolicy.RuntimeSetup, 0, true)]
    public void OnlyAutoLooksAtTheProgram(StartupSnapshotPolicy policy, int registeredTypes, bool expected) =>
        Assert.Equal(expected, _selector.Selects(policy, registeredTypes));

    [Fact]
    public void RejectsAnUnknownPolicy() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => _selector.Selects((StartupSnapshotPolicy)99, 1));
}
