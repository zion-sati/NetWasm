// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.YoungObjects;
using static NetWasm.Compiler.GarbageCollection.Tests.YoungObjects.YoungObjectFixtures;

namespace NetWasm.Compiler.GarbageCollection.Tests.YoungObjects;

// The walk over a body's blocks and instructions, with the actors it asks faked: where it resets, ages and follows the
// stack, and which stores it reports.
public sealed class YoungObjectStoreFinderTests
{
    private readonly Exposed _exposed = new();
    private readonly YoungThis _youngThis = new();
    private readonly Stores _stores = new();
    private readonly Follower _follower = new();
    private readonly Ager _ager = new();
    private readonly Resetter _resetter = new();

    [Fact]
    public void ReportsTheStoresTheProverAcceptsAndFollowsEveryInstruction()
    {
        // 0 nop; 1 nop; 2 ret
        var body = Body([(CilOperation.Nop, None), (CilOperation.Nop, None), (CilOperation.Return, None)]);
        _stores.Accepted = [1];

        var found = Finder().Find(body, Safepoints());

        Assert.Equal([1], found);
        Assert.Equal([0, 1, 2], _follower.Offsets);
        Assert.Equal([0, 1, 2], _stores.Offsets);
        Assert.Equal([0], _resetter.Depths);
        Assert.Same(body.Body, _exposed.Body);
        Assert.Same(body, _youngThis.Method);
    }

    [Fact]
    public void AFollowerThatCannotGoOnEndsTheBlockButNotTheMethod()
    {
        // 0 nop; 1 nop; 2 brtrue 4; 3 nop; 4 ret
        var body = Body([(CilOperation.Nop, None), (CilOperation.Nop, None), (CilOperation.BranchIfTrue, Tgt(4)), (CilOperation.Nop, None),
            (CilOperation.Return, None)]);
        _follower.StopAt = 1;

        Finder().Find(body, Safepoints());

        Assert.Equal([0, 1, 3, 4], _follower.Offsets);
    }

    [Fact]
    public void ABlockWhoseFirstInstructionHasNoStackIsSkipped()
    {
        // 0 brtrue 2; 1 nop; 2 ret, the second block's stack unknown
        var body = Body([(CilOperation.BranchIfTrue, Tgt(2)), (CilOperation.Nop, None), (CilOperation.Return, None)], withoutStacks: 1);

        Finder().Find(body, Safepoints());

        Assert.Equal([0, 2], _follower.Offsets);
        Assert.Equal([0, 0], _resetter.Depths);
    }

    [Fact]
    public void AnInstructionWhoseNextHasNoStackIsFollowedWithNoNextStack()
    {
        // 0 nop; 1 nop; 2 ret
        var body = Body([(CilOperation.Nop, None), (CilOperation.Nop, None), (CilOperation.Return, None)], withoutStacks: 1);

        Finder().Find(body, Safepoints());

        Assert.Equal([true, false, true], _follower.NextIsDefault);
    }

    [Fact]
    public void AtASafepointTheStackAndTheLocalsAgeBeforeTheInstructionIsFollowed()
    {
        // 0 nop; 1 nop; 2 ret
        var body = Body([(CilOperation.Nop, None), (CilOperation.Nop, None), (CilOperation.Return, None)]);
        _follower.YoungLocalAt = 0;

        Finder().Find(body, Safepoints(1));

        Assert.Equal(1, _ager.Calls);
        // Followed as young at offset 0, forgotten where the safepoint is, before offset 1 is followed.
        Assert.Equal([0, 0, 0], _follower.YoungLocalCounts);
        Assert.Equal([Safepoint(1)], _follower.Maps.Where(map => map is not null));
    }

    [Fact]
    public void AnInstructionAtASafepointIsFollowedWithItsMap()
    {
        var body = Body([(CilOperation.Nop, None), (CilOperation.Return, None)]);

        Finder().Find(body, Safepoints(1));

        Assert.Equal([false, true], _follower.Maps.Select(map => map is not null));
    }

    // A load of this in a block that starts with it young gives a young value without asking the follower.
    [Fact]
    public void ALoadOfAYoungThisIsAYoungValueTheFollowerIsNotAskedAbout()
    {
        // 0 ldarg.0; 1 nop; 2 ret
        var body = Body([(CilOperation.LoadArgument, Idx(0)), (CilOperation.Nop, None), (CilOperation.Return, None)],
            [Depth(0), Depth(1), Depth(1)]);
        _youngThis.Result = [true];

        Finder().Find(body, Safepoints());

        Assert.Equal([1, 2], _follower.Offsets);
        Assert.Equal("Y", _follower.Stacks[0]);
        Assert.Equal([0], _resetter.Depths);
    }

    [Fact]
    public void AStackDeeperThanTheNextOneIsForgotten()
    {
        // 0 ldarg.0; 1 nop; 2 ret, with the next stack stated two deep
        var body = Body([(CilOperation.LoadArgument, Idx(0)), (CilOperation.Nop, None), (CilOperation.Return, None)],
            [Depth(0), Depth(2), Depth(2)]);
        _youngThis.Result = [true];

        Finder().Find(body, Safepoints());

        Assert.Equal([0, 2], _resetter.Depths);
    }

    [Fact]
    public void ALoadOfThisEndingTheBlockEndsTheWalkOfIt()
    {
        // 0 brtrue 2; 1 ldarg.0; 2 ret: the load of this ends the second block
        var body = Body([(CilOperation.BranchIfTrue, Tgt(2)), (CilOperation.LoadArgument, Idx(0)), (CilOperation.Return, None)],
            [Depth(0), Depth(0), Depth(1)]);
        _youngThis.Result = [true, true, true];

        Finder().Find(body, Safepoints());

        Assert.Equal([0, 2], _follower.Offsets);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnythingButAYoungThisInABlockThatStartsWithItYoungGoesToTheFollower(bool collects)
    {
        // 0 ldarg.0; 1 ldarg.0; 2 ret: a safepoint at the first makes this old from there
        var body = Body([(CilOperation.LoadArgument, Idx(0)), (CilOperation.LoadArgument, Idx(1)), (CilOperation.Return, None)]);
        _youngThis.Result = collects ? [false] : null;

        Finder().Find(body, Safepoints());

        Assert.Equal([0, 1, 2], _follower.Offsets);
    }

    [Fact]
    public void ASafepointMakesThisOldForTheRestOfTheBlock()
    {
        // 0 nop; 1 ldarg.0; 2 ret, with a safepoint at 0
        var body = Body([(CilOperation.Nop, None), (CilOperation.LoadArgument, Idx(0)), (CilOperation.Return, None)]);
        _youngThis.Result = [true];

        Finder().Find(body, Safepoints(0));

        Assert.Equal([0, 1, 2], _follower.Offsets);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var body = Body([(CilOperation.Return, None)]);
        var finder = Finder();

        Assert.Throws<ArgumentNullException>(() => new YoungObjectStoreFinder(null!, _youngThis, _stores, _follower, _ager, _resetter));
        Assert.Throws<ArgumentNullException>(() => new YoungObjectStoreFinder(_exposed, null!, _stores, _follower, _ager, _resetter));
        Assert.Throws<ArgumentNullException>(() => new YoungObjectStoreFinder(_exposed, _youngThis, null!, _follower, _ager, _resetter));
        Assert.Throws<ArgumentNullException>(() => new YoungObjectStoreFinder(_exposed, _youngThis, _stores, null!, _ager, _resetter));
        Assert.Throws<ArgumentNullException>(() => new YoungObjectStoreFinder(_exposed, _youngThis, _stores, _follower, null!, _resetter));
        Assert.Throws<ArgumentNullException>(() => new YoungObjectStoreFinder(_exposed, _youngThis, _stores, _follower, _ager, null!));
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, Safepoints()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(body, null!));
    }

    private YoungObjectStoreFinder Finder() => new(_exposed, _youngThis, _stores, _follower, _ager, _resetter);

    private sealed class Exposed : IExposedLocalFinder
    {
        public CilMethodBody? Body { get; private set; }

        public IReadOnlySet<int> Find(CilMethodBody body)
        {
            Body = body;
            return new HashSet<int>();
        }
    }

    private sealed class YoungThis : IYoungThisBlockFinder
    {
        public bool[]? Result { get; set; }

        public ManagedMethodBody? Method { get; private set; }

        public bool[]? Find(ManagedMethodBody method, IReadOnlyDictionary<int, SafepointRootMap> safepoints)
        {
            Method = method;
            return Result;
        }
    }

    private sealed class Stores : IYoungStoreProver
    {
        public HashSet<int> Accepted { get; set; } = [];

        public List<int> Offsets { get; } = [];

        public bool Prove(CilInstruction instruction, IReadOnlyList<YoungValue> stack)
        {
            Offsets.Add(instruction.Offset);
            return Accepted.Contains(instruction.Offset);
        }
    }

    private sealed class Follower : IYoungInstructionFollower
    {
        public int StopAt { get; set; } = -1;

        public int YoungLocalAt { get; set; } = -1;

        public List<int> Offsets { get; } = [];

        public List<string> Stacks { get; } = [];

        public List<bool> NextIsDefault { get; } = [];

        public List<int> YoungLocalCounts { get; } = [];

        public List<SafepointRootMap?> Maps { get; } = [];

        public bool Follow(
            CilInstruction instruction,
            List<YoungValue> stack,
            HashSet<int> youngLocals,
            IReadOnlySet<int> exposed,
            SafepointRootMap? map,
            ImmutableArray<CliValueKind> next)
        {
            Offsets.Add(instruction.Offset);
            Stacks.Add(Letters(stack));
            NextIsDefault.Add(next.IsDefault);
            YoungLocalCounts.Add(youngLocals.Count);
            Maps.Add(map);
            if (instruction.Offset == YoungLocalAt) youngLocals.Add(7);
            return instruction.Offset != StopAt;
        }
    }

    private sealed class Ager : IYoungStackAger
    {
        public int Calls { get; private set; }

        public void Age(List<YoungValue> stack) => Calls++;
    }

    private sealed class Resetter : IYoungStackResetter
    {
        public List<int> Depths { get; } = [];

        public void Reset(List<YoungValue> stack, int depth)
        {
            Depths.Add(depth);
            stack.Clear();
            stack.AddRange(Enumerable.Repeat(YoungValue.Other, depth));
        }
    }
}
