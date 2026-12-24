// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TryReentries;
using static NetWasm.Compiler.Metadata.Tests.TryReentries.TryReentryFixtures;

namespace NetWasm.Compiler.Metadata.Tests.TryReentries;

public sealed class TryEntryPlannerTests
{
    [Fact]
    public void TriesGoOutermostFirstAndTheReenteredOnesGetLocalsAndTheirTargets()
    {
        var reentries = new Dictionary<int, TryReentry>
        {
            [20] = new(Try(5, 9), 7),
            [21] = new(Outer, 3),
            [22] = new(Try(5, 9), 6),
            [23] = new(Try(5, 9), 7),
        };

        var plan = new TryEntryPlanner().Plan(new HashSet<ExceptionZone> { Try(5, 9), Inner, Outer }, reentries, 4);

        Assert.Equal([0, 5], plan.TriesAt.Keys.Order());
        Assert.Equal([Outer, Inner], plan.TriesAt[0]);
        Assert.Equal([Try(5, 9)], plan.TriesAt[5]);
        Assert.Equal(new Dictionary<ExceptionZone, int> { [Outer] = 4, [Try(5, 9)] = 5 }, plan.Locals);
        Assert.Equal(2, plan.Targets.Count);
        Assert.Equal([7, 6], plan.Targets[Try(5, 9)]);
        Assert.Equal([3], plan.Targets[Outer]);
    }
}
