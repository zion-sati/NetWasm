// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Pipeline.HotReload;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class BaseModuleChangeCollectorTests
{
    private readonly BaseModuleChangeCollector _collector = new();

    [Fact]
    public void TheModuleTheFirstEditChangesIsTheBase()
    {
        var changes = _collector.Collect("first", null, new([7, 5], [new(40, [1, 2])]) { From = "first", OwnData = [new(16, [3])], StateInitializer = 3 })!;

        Assert.Equal("first", changes.Base);
        Assert.Equal([5, 7], changes.Functions);
        Assert.Equal([new(16, 1), new(40, 2)], changes.Data);
        Assert.Equal(3, changes.StateInitializer);
    }

    [Fact]
    public void ALaterEditJoinsThoseBeforeIt()
    {
        var changes = _collector.Collect("first", new("first", [5, 7], [new(16, 4), new(40, 2)], 3),
            new([6, 7, 90], [new(41, [1, 2, 3]), new(80, [])]) { From = "second" })!;

        Assert.Equal("first", changes.Base);
        Assert.Equal([5, 6, 7, 90], changes.Functions);
        Assert.Equal([new(16, 4), new(40, 4)], changes.Data);
        Assert.Equal(3, changes.StateInitializer);
        Assert.Equal(8, _collector.Collect("first", changes, new([], []) { StateInitializer = 8 })!.StateInitializer);
    }

    // One in another, one right after another, and one apart.
    [Fact]
    public void DataThatTouchesIsOneRange() => Assert.Equal([new(16, 8), new(25, 1)],
        _collector.Collect("first", new("first", [], [new(16, 6)], null), new([], [new(25, [1]), new(18, [1]), new(22, [1, 2])]))!.Data);

    // The build before was stopped, or something asked for the module whole.
    [Theory]
    [InlineData(null)]
    [InlineData("another")]
    public void NothingIsCollectedForAnotherBaseThanTheWholeModule(string? whole)
    {
        Assert.Null(_collector.Collect(whole, new("first", [5], [], null), new([6], []) { From = "second" }));
        Assert.Null(_collector.Collect(whole, null, new([6], []) { From = "second" }));
    }

    [Fact]
    public void NeedsAnEdit() => Assert.Throws<ArgumentNullException>("edit", () => _collector.Collect(null, null, null!));
}
