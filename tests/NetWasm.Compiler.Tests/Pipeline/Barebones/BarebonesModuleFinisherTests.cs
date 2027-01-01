// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class BarebonesModuleFinisherTests
{
    // Nothing links a barebones module later, so the compile links and optimizes it itself.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ABarebonesModuleIsLinkedAndThenOptimized(bool exceptions)
    {
        var emitted = StageFixtures.Emission.Result with { BarebonesExceptions = exceptions };
        var linked = new List<object?[]>();
        var optimized = new List<object?[]>();
        var run = StageFixtures.Run();

        var module = new BarebonesModuleFinisher(
            StageFixtures.Recording<IBarebonesLibraryLinker>(linked, new byte[] { 5 }),
            StageFixtures.Recording<IBarebonesModuleOptimizer>(optimized, new byte[] { 7 })).Finish(run, emitted, [1]);

        Assert.Equal([7], module);
        Assert.Equal([emitted, run.Options], Assert.Single(linked));
        Assert.Equal([new byte[] { 5 }, run.Options, exceptions], Assert.Single(optimized));
        Assert.Equal("barebones optimization", run.Stage);
    }

    [Fact]
    public void NeedsItsParts()
    {
        var (linker, optimizer) = (StageFixtures.Silent<IBarebonesLibraryLinker>(), StageFixtures.Silent<IBarebonesModuleOptimizer>());

        Assert.Throws<ArgumentNullException>("libraries", () => new BarebonesModuleFinisher(null!, optimizer));
        Assert.Throws<ArgumentNullException>("optimizer", () => new BarebonesModuleFinisher(linker, null!));
        Assert.Throws<ArgumentNullException>("run", () => new BarebonesModuleFinisher(linker, optimizer).Finish(null!, StageFixtures.Emission.Result, []));
    }
}
