// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.LeaveChains;
using static NetWasm.Compiler.Metadata.Tests.LeaveChains.LeaveChainFixtures;

namespace NetWasm.Compiler.Metadata.Tests.LeaveChains;

public sealed class LeaveChainPlannerTests
{
    private static readonly int[] Innermost = [1, 1, 2, 2, 3, -1];

    private readonly FakeScopes _scopes = new();
    private readonly FakeInnermost _innermost = new();
    private readonly FakeLeaves _leaves = new(NestedExits());
    private readonly FakePassed _passed = new();
    private readonly FakeLaterGroups _laterGroups = new(new Dictionary<int, LeaveExit> { [1] = new([1, 0], 5) });
    private readonly FakeHops _hops = new(NestedHops());

    [Fact]
    public void PlansTheHopsOfTheLeavesThatAreNotSetAside()
    {
        var plan = Planner().Plan(Nested, NestedRegions);

        Assert.NotNull(plan);
        Assert.Same(_scopes.Scopes, plan.Scopes);
        Assert.Same(_hops.Hops, plan.Hops);
        Assert.Equal([NestedRegions], _scopes.Asked);
        Assert.Equal([(Nested, _scopes.Scopes)], _innermost.Asked);
        Assert.Equal([(Nested, _scopes.Scopes, Innermost)], _leaves.Asked);
        Assert.Equal([_leaves.Exits], _passed.Asked);
        Assert.Equal([(_leaves.Exits, _scopes.Scopes, NestedRegions)], _laterGroups.Asked);
        // The passage counts every leave, the hops are chosen from those that remain.
        Assert.Equal([(Nested, _laterGroups.Kept, _passed.Passage)], _hops.Asked);
    }

    [Fact]
    public void ABodyWithoutRegionsHasNothingToChain()
    {
        Assert.Null(Planner().Plan(Nested, []));
        Assert.Empty(_scopes.Asked);
    }

    [Fact]
    public void ABodyWithoutLeavesHasNothingToChain()
    {
        Assert.Null(Planner().Plan([At(0, CilOperation.Nop), At(1, CilOperation.Return)], NestedRegions));
        Assert.Empty(_scopes.Asked);
    }

    [Fact]
    public void LeavesThatKeepTheirTargetHaveNothingToChain()
    {
        var planner = new LeaveChainPlanner(
            _scopes, _innermost, _leaves, _passed, _laterGroups,
            new FakeHops(new ChainHops([], new Dictionary<ChainStep, int>(), new Dictionary<int, ChainStep>())));

        Assert.Null(planner.Plan(Nested, NestedRegions));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new LeaveChainPlanner(null!, _innermost, _leaves, _passed, _laterGroups, _hops));
        Assert.Throws<ArgumentNullException>(() => new LeaveChainPlanner(_scopes, null!, _leaves, _passed, _laterGroups, _hops));
        Assert.Throws<ArgumentNullException>(() => new LeaveChainPlanner(_scopes, _innermost, null!, _passed, _laterGroups, _hops));
        Assert.Throws<ArgumentNullException>(() => new LeaveChainPlanner(_scopes, _innermost, _leaves, null!, _laterGroups, _hops));
        Assert.Throws<ArgumentNullException>(() => new LeaveChainPlanner(_scopes, _innermost, _leaves, _passed, null!, _hops));
        Assert.Throws<ArgumentNullException>(() => new LeaveChainPlanner(_scopes, _innermost, _leaves, _passed, _laterGroups, null!));
    }

    private LeaveChainPlanner Planner() => new(_scopes, _innermost, _leaves, _passed, _laterGroups, _hops);

    private sealed class FakeScopes : IExceptionScopeFinder
    {
        public ExceptionScopes Scopes { get; } = new([new(0, 4)], [-1], [0]);

        public List<ImmutableArray<CilExceptionRegion>> Asked { get; } = [];

        public ExceptionScopes Find(ImmutableArray<CilExceptionRegion> regions)
        {
            Asked.Add(regions);
            return Scopes;
        }
    }

    private sealed class FakeInnermost : IInnermostScopeFinder
    {
        public List<(ImmutableArray<CilInstruction> Instructions, ExceptionScopes Scopes)> Asked { get; } = [];

        public int[] Find(ImmutableArray<CilInstruction> instructions, ExceptionScopes scopes)
        {
            Asked.Add((instructions, scopes));
            return Innermost;
        }
    }

    private sealed class FakeLeaves(IReadOnlyDictionary<int, LeaveExit> exits) : IMultiScopeLeaveFinder
    {
        public IReadOnlyDictionary<int, LeaveExit> Exits { get; } = exits;

        public List<(ImmutableArray<CilInstruction> Instructions, ExceptionScopes Scopes, int[] Innermost)> Asked { get; } = [];

        public IReadOnlyDictionary<int, LeaveExit> Find(ImmutableArray<CilInstruction> instructions, ExceptionScopes scopes, int[] innermost)
        {
            Asked.Add((instructions, scopes, innermost));
            return Exits;
        }
    }

    private sealed class FakePassed : IPassedTargetFinder
    {
        public ScopePassage Passage { get; } = NestedPassage();

        public List<IReadOnlyDictionary<int, LeaveExit>> Asked { get; } = [];

        public ScopePassage Find(IReadOnlyDictionary<int, LeaveExit> exits)
        {
            Asked.Add(exits);
            return Passage;
        }
    }

    private sealed class FakeLaterGroups(IReadOnlyDictionary<int, LeaveExit> kept) : ILaterGroupLeaveFilter
    {
        public IReadOnlyDictionary<int, LeaveExit> Kept { get; } = kept;

        public List<(IReadOnlyDictionary<int, LeaveExit> Exits, ExceptionScopes Scopes, ImmutableArray<CilExceptionRegion> Regions)> Asked { get; } = [];

        public IReadOnlyDictionary<int, LeaveExit> Filter(
            IReadOnlyDictionary<int, LeaveExit> exits,
            ExceptionScopes scopes,
            ImmutableArray<CilExceptionRegion> regions)
        {
            Asked.Add((exits, scopes, regions));
            return Kept;
        }
    }

    private sealed class FakeHops(ChainHops hops) : IChainHopSelector
    {
        public ChainHops Hops { get; } = hops;

        public List<(ImmutableArray<CilInstruction> Instructions, IReadOnlyDictionary<int, LeaveExit> Exits, ScopePassage Passage)> Asked { get; } = [];

        public ChainHops Select(ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, LeaveExit> exits, ScopePassage passage)
        {
            Asked.Add((instructions, exits, passage));
            return Hops;
        }
    }
}
