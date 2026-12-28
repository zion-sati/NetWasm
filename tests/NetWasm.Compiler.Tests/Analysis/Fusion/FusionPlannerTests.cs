// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class FusionPlannerTests
{
    private static readonly MethodInstanceModel Root = Method(9, "Root", isStatic: true, Other);
    private static readonly MethodInstanceModel Next = Method(1, "Next", isStatic: false, Pair);
    private readonly Parts _parts = new();

    private FusionPlanner Planner() => new(new NonFallthroughEntryFinder(), _parts, _parts, _parts, _parts, _parts);

    private int[] Plan(int maximum = 100) =>
        [.. Planner().Plan(Root, Code(), maximum).Calls.Select(static call => call.Call)];

    // Two objects made, and instructions for the calls to be at, each inlined out of the method its offset names.
    private static CilMethodBody Code()
    {
        var code = new CilBuilder().New(0).New(1);
        for (var index = 4; index < 20; index++) code.Op(CilOperation.Nop);
        var body = Body(code.Return());
        return body with { Instructions = [.. body.Instructions.Select(static call => call with { InlinedFrom = new($"{call.Offset}", null) })] };
    }

    private void Object(int local, params (int Call, int? Size)[] calls)
    {
        _parts.Allocations.Add(Allocation(_parts.Allocations.Count * 2, local));
        _parts.Plans.Add(local, [.. calls.Select(static call => new ObjectCall(call.Call, Next, 0))]);
        foreach (var (call, size) in calls) _parts.Sizes[call] = size;
    }

    [Fact]
    public void TheCallsOfEveryObjectAreGivenInOrder()
    {
        Object(0, (7, 10), (3, 10));
        Object(1, (5, 10));

        Assert.Equal([3, 5, 7], Plan());
        Assert.All(_parts.Measured, static asked => Assert.Same(Root, asked));
    }

    // The fake gives the plan of a group's last object.
    [Fact]
    public void ObjectsThatMeetArePlannedOnce()
    {
        Object(0, (7, 10));
        Object(1, (5, 10));
        _parts.Together = true;

        Assert.Equal([5], Plan());
    }

    [Fact]
    public void EachCallIsMeasuredWithTheMethodsItWasInlinedThrough()
    {
        Object(0, (7, 10), (3, 10));

        Plan();

        Assert.Equal(["7", "3"], _parts.Chains.Select(static chain => chain!.Method));
    }

    // Two objects passed to one call share it.
    [Fact]
    public void ACallTwoObjectsShareIsGivenOnce()
    {
        Object(0, (3, 10));
        Object(1, (3, 10));

        Assert.Equal([3], Plan());
    }

    // All of its calls or none.
    [Fact]
    public void AnObjectWithACallTheInlinerKeepsHasNoneOfItsCallsGiven()
    {
        Object(0, (3, 10), (5, null));
        Object(1, (7, 10));

        Assert.Equal([7], Plan());
    }

    [Fact]
    public void ObjectsShareTheBudgetInOrder()
    {
        Object(0, (3, 40), (5, 20));
        Object(1, (7, 40));

        Assert.Equal([3, 5, 7], Plan(100));
        Assert.Equal([3, 5], Plan(99));
        // What the first does not take is left for the second.
        Assert.Equal([7], Plan(59));
    }

    // Those of an object that is not planned are not among them.
    [Theory]
    [InlineData(100, 100)]
    [InlineData(99, 60)]
    [InlineData(39, 0)]
    public void ThePlanSaysWhatItsCallsBringIn(int maximum, int instructions)
    {
        Object(0, (3, 40), (5, 20));
        Object(1, (7, 40));

        Assert.Equal(instructions, Planner().Plan(Root, Code(), maximum).Instructions);
    }

    [Fact]
    public void AnObjectRefusedOrPassedToNoCallGivesNone()
    {
        Object(0);
        _parts.Allocations.Add(Allocation(2, 1));

        Assert.Empty(Plan());
        Assert.Empty(_parts.Measured);
    }

    // The common case costs one look at the instructions.
    [Fact]
    public void ABodyThatMakesNoObjectIsNotRead()
    {
        Assert.Empty(Planner().Plan(Root, Body(new CilBuilder().Return()), 100).Calls);
        Assert.False(_parts.Searched);

        Assert.Empty(Plan());
        Assert.True(_parts.Searched);
        Assert.False(_parts.Read);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var entries = new NonFallthroughEntryFinder();

        Assert.Throws<ArgumentNullException>(() => new FusionPlanner(null!, _parts, _parts, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new FusionPlanner(entries, null!, _parts, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new FusionPlanner(entries, _parts, null!, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new FusionPlanner(entries, _parts, _parts, null!, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new FusionPlanner(entries, _parts, _parts, _parts, null!, _parts));
        Assert.Throws<ArgumentNullException>(() => new FusionPlanner(entries, _parts, _parts, _parts, _parts, null!));
        Assert.Throws<ArgumentNullException>(() => Planner().Plan(null!, Body(new CilBuilder().Return()), 1));
        Assert.Throws<ArgumentNullException>(() => Planner().Plan(Root, null!, 1));
    }

    // Allocations with the calls planned for each by its local, and what each call brings in.
    private sealed class Parts : IReplaceableAllocationFinder, IObjectReplacementMethodReader, IAllocationGrouper, IObjectFusionPlanner, IPlannedCallMeasurer
    {
        public List<ReplaceableAllocation> Allocations { get; } = [];

        public Dictionary<int, ImmutableArray<ObjectCall>> Plans { get; } = [];

        public Dictionary<int, int?> Sizes { get; } = [];

        public List<MethodInstanceModel> Measured { get; } = [];

        public List<InlineChain?> Chains { get; } = [];

        public bool Searched { get; private set; }

        public bool Read { get; private set; }

        public IReadOnlyList<ReplaceableAllocation> Find(CilMethodBody body, IReadOnlySet<int> entries)
        {
            Searched = true;
            return Allocations;
        }

        ObjectReplacementMethod IObjectReplacementMethodReader.Read(CilMethodBody body, IReadOnlySet<int> entries)
        {
            Read = true;
            return Facts(body);
        }

        public bool Together { get; set; }

        public IReadOnlyList<ImmutableArray<ReplaceableAllocation>> Group(
            ObjectReplacementMethod method, IReadOnlyList<ReplaceableAllocation> allocations) =>
            Together ? [[.. allocations]] : [.. allocations.Select(static allocation => ImmutableArray.Create(allocation))];

        public ImmutableArray<ObjectCall> Plan(ObjectReplacementMethod method, ImmutableArray<ReplaceableAllocation> allocations) =>
            Plans.GetValueOrDefault(allocations[^1].Local);

        public int? Measure(MethodInstanceModel method, ObjectCall call, InlineChain? chain, CliTypeIdentity exactType, int limit)
        {
            Measured.Add(method);
            Chains.Add(chain);
            return Sizes[call.Call] is { } size && size <= limit ? size : null;
        }
    }
}
