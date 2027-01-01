// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.SettledPrograms;

namespace NetWasm.Compiler.Tests.Analysis.SettledPrograms;

public sealed class SettledMethodOptimizerFactoryTests
{
    // It needs none of what an optimizer reads.
    [Fact]
    public void CreatesTheOptimizerThatLeavesBodiesAsTheyAre() => Assert.IsType<SettledMethodOptimizer>(
        new SettledMethodOptimizerFactory().Create(null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!,
            null!, null!, null!, null!, null!, null!, null!, 4));
}
