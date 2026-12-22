// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.LeaveChains;
using static NetWasm.Compiler.Metadata.Tests.LeaveChains.LeaveChainFixtures;

namespace NetWasm.Compiler.Metadata.Tests.LeaveChains;

public sealed class PassedTargetFinderTests
{
    private readonly PassedTargetFinder _finder = new();

    [Fact]
    public void ASeveralLeavesTowardsOneTargetLeadToIt()
    {
        var passage = _finder.Find(NestedExits());

        Assert.Equal(new Dictionary<int, int> { [0] = 5 }, passage.Targets);
        Assert.True(passage.Leads(0, 5));
        Assert.False(passage.Leads(0, 6));
    }

    [Fact]
    public void AScopePassedTowardsTwoTargetsLeadsToNone()
    {
        var passage = _finder.Find(new Dictionary<int, LeaveExit> { [0] = new([1, 0], 4), [2] = new([2, 0], 5) });

        Assert.Equal(ScopePassage.Several, passage.Targets[0]);
        Assert.False(passage.Leads(0, 4));
        Assert.False(passage.Leads(0, 5));
    }

    [Fact]
    public void AScopeStaysPassedTowardsSeveralTargetsWhateverComesNext()
    {
        var passage = _finder.Find(new Dictionary<int, LeaveExit>
        {
            [0] = new([1, 0], 4),
            [1] = new([2, 0], 5),
            [2] = new([3, 0], 5),
        });

        Assert.Equal(ScopePassage.Several, passage.Targets[0]);
    }

    [Fact]
    public void TheFirstScopeAnExitLeavesIsNotPassedThrough()
    {
        var passage = _finder.Find(new Dictionary<int, LeaveExit> { [0] = new([3, 2, 1], 9) });

        Assert.Equal(new Dictionary<int, int> { [2] = 9, [1] = 9 }, passage.Targets);
    }

    [Fact]
    public void NoLeavesPassNoScope() =>
        Assert.Empty(_finder.Find(new Dictionary<int, LeaveExit>()).Targets);
}
