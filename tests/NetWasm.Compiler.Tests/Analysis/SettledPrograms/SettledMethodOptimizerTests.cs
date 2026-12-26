// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.SettledPrograms;

namespace NetWasm.Compiler.Tests.Analysis.SettledPrograms;

public sealed class SettledMethodOptimizerTests
{
    [Fact]
    public void LeavesABodyAsItIs()
    {
        var method = ValidationTestData.ManagedMethodBody();

        Assert.Same(method.Body, new SettledMethodOptimizer().Optimize(method));
    }

    [Fact]
    public void NeedsAMethod() => Assert.Throws<ArgumentNullException>(() => new SettledMethodOptimizer().Optimize(null!));
}
