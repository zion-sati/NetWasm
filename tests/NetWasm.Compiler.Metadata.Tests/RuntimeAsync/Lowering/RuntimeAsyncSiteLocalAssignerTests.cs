// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncSiteLocalAssignerTests
{
    private readonly RuntimeAsyncSiteLocalAssigner _assigner = new();

    // The k-th local of a type one await takes is the k-th of every other's.
    [Fact]
    public void SharesLocalsByTypeAmongAwaits()
    {
        var assigned = _assigner.Assign([Site(1, 0, Integer, Integer), Site(2, 1, Integer) with { FusedTask = ValueTask() }]);

        var (first, second) = (assigned.Sites[0], assigned.Sites[1]);
        Assert.Equal(Task(), first.Temporary.Type);
        Assert.Equal(ValueTask(), second.Temporary.Type);
        Assert.NotSame(first.Spills[0], first.Spills[1]);
        Assert.Same(first.Spills[0], second.Spills[0]);
        Assert.Equal([first.Temporary, first.Spills[0], first.Spills[1], second.Temporary], assigned.Locals);
    }

    [Fact]
    public void KeepsEachAwaitsResumeLabel()
    {
        var site = Site(1, 0);

        Assert.Same(site.Resume, _assigner.Assign([site]).Sites[0].Resume);
    }
}
