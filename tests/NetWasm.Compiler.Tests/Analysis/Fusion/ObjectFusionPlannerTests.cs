// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class ObjectFusionPlannerTests
{
    private static readonly MethodInstanceModel Next = Method(1, "Next", isStatic: false, Pair);
    private readonly Parts _parts = new();
    private readonly ObjectFusionPlanner _planner;

    public ObjectFusionPlannerTests() =>
        _planner = new(new ObjectLocalFinder(new ObjectCopyReader()), new ObjectCopyReader(), _parts, _parts, _parts, _parts, _parts);

    // The new object in local 0, then the code.
    private ImmutableArray<ObjectCall> Plan(CilBuilder code, params CilExceptionRegion[] regions) =>
        _planner.Plan(Facts(Body(code.Return(), regions)), [Allocation(0, 0)]);

    private static CilBuilder New() => new CilBuilder().New(0);

    private static CilBuilder Drop(CilBuilder code, int local) => code.Load(local).Op(CilOperation.Pop);

    [Fact]
    public void TheCallsAreGivenWhereReplacementTakesEveryOtherUse()
    {
        _parts.Calls.Add(4);

        var calls = Plan(Drop(Drop(Drop(New(), 0), 0), 0));

        Assert.Equal([new ObjectCall(5, Next, 0)], calls.ToArray());
    }

    // The proof is of every load, the calls' too, so an object called is never null.
    [Fact]
    public void TheCallsJoinTheUsesThatAreProven()
    {
        _parts.Calls.Add(4);

        Plan(Drop(Drop(New(), 0), 0));

        Assert.Equal([(2, 3), (4, 5)], _parts.Proven);
        Assert.Equal([(2, 3), (4, 5)], _parts.Checked);
    }

    // The delegate's creation takes the object, and the calls that take the delegate are planned with the object's own.
    [Fact]
    public void AnObjectADelegateHoldsHasTheDelegatesCalls()
    {
        _parts.Calls.Add(2);
        _parts.Held.Add(4, new(5, [new(8, Next, 1), new(9, Next, 1)]));

        var calls = Plan(Drop(Drop(New(), 0), 0));

        Assert.Equal([new(3, Next, 0), new(8, Next, 1), new ObjectCall(9, Next, 1)], calls.ToArray());
        Assert.Equal([(2, 3), (4, 5)], _parts.Proven);
    }

    [Fact]
    public void AnObjectPassedToNoCallHasNone()
    {
        var calls = Plan(Drop(New(), 0));

        Assert.False(calls.IsDefault);
        Assert.Empty(calls);
    }

    [Fact]
    public void OneUnknownUseRefusesTheObject()
    {
        _parts.Calls.Add(4);
        _parts.Unknown.Add(2);

        Assert.True(Plan(Drop(Drop(New(), 0), 0)).IsDefault);
    }

    [Fact]
    public void AnAddressTakenRefusesTheObject() =>
        Assert.True(Plan(New().Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop)).IsDefault);

    [Fact]
    public void ACopyHoldsTheObjectAndAnotherValueRefusesIt()
    {
        _parts.Calls.Add(4);
        Assert.Equal([new ObjectCall(5, Next, 0)], Plan(Drop(New().Copy(0, 1), 1)).ToArray());

        Assert.True(Plan(New().Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 0)).IsDefault);
        Assert.True(Plan(New().Copy(2, 0)).IsDefault);
        // Another local's stores and addresses do not matter.
        Assert.False(Plan(New().Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 2).Local(CilOperation.LoadLocalAddress, 2)
            .Op(CilOperation.Pop)).IsDefault);
    }

    // One path stores the first object to the local, the other the second, so the calls and the proof are of both.
    [Fact]
    public void ObjectsThatMeetArePlannedTogether()
    {
        _parts.Calls.Add(8);
        var body = Body(New().Copy(0, 2).New(1).Copy(1, 2).Load(2).Op(CilOperation.Pop).Return());

        Assert.Equal([new ObjectCall(9, Next, 0)], _planner.Plan(Facts(body), [Allocation(0, 0), Allocation(4, 1)]).ToArray());
        Assert.Equal([0, 4], _parts.Made);
        // Each alone finds the other's store in the local they share.
        Assert.True(_planner.Plan(Facts(body), [Allocation(0, 0)]).IsDefault);
        Assert.True(_planner.Plan(Facts(body), [Allocation(4, 1)]).IsDefault);
    }

    // The freshness walk does not follow a handler's stores out of it.
    [Fact]
    public void ACopyInAHandlerRefusesTheObject()
    {
        CilBuilder Code() => New().Op(CilOperation.Nop).Copy(0, 1);

        Assert.True(Plan(Code().Op(CilOperation.EndFinally),
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 2, 1, 3, 3, null, null)).IsDefault);
        Assert.False(Plan(Code()).IsDefault);
    }

    [Fact]
    public void AnObjectNotProvenNewestAtEveryUseIsRefused()
    {
        _parts.Proves = false;
        Assert.True(Plan(Drop(New(), 0)).IsDefault);

        _parts.Proves = true;
        _parts.Interrupted = true;
        Assert.True(Plan(Drop(New(), 0)).IsDefault);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var copies = new ObjectCopyReader();
        var locals = new ObjectLocalFinder(copies);

        Assert.Throws<ArgumentNullException>(() => new ObjectFusionPlanner(null!, copies, _parts, _parts, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectFusionPlanner(locals, null!, _parts, _parts, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectFusionPlanner(locals, copies, null!, _parts, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectFusionPlanner(locals, copies, _parts, null!, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectFusionPlanner(locals, copies, _parts, _parts, null!, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectFusionPlanner(locals, copies, _parts, _parts, _parts, null!, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectFusionPlanner(locals, copies, _parts, _parts, _parts, _parts, null!));
        Assert.Throws<ArgumentNullException>(() => _planner.Plan(null!, [Allocation(0, 0)]));
    }

    // Uses replacement takes, but for the loads that are calls and the ones nothing knows.
    private sealed class Parts : IObjectUseReader, IObjectPassageReader, IDelegatePassageReader, IObjectUseInterruptionDetector, IObjectFreshnessProver
    {
        public HashSet<int> Calls { get; } = [];

        public HashSet<int> Unknown { get; } = [];

        public Dictionary<int, DelegatePassage> Held { get; } = [];

        public bool Proves { get; set; } = true;

        public bool Interrupted { get; set; }

        public (int, int)[] Proven { get; private set; } = [];

        public (int, int)[] Checked { get; private set; } = [];

        public int[] Made { get; private set; } = [];

        public ObjectUse? Read(ObjectReplacementMethod method, IReadOnlySet<int> locals, int load) =>
            Calls.Contains(load) || Unknown.Contains(load) || Held.ContainsKey(load) ? null : new(load, load + 1, ObjectUseKind.Drop, null);

        public ObjectCall? Read(ObjectReplacementMethod method, int load, CliTypeIdentity exactType) =>
            Calls.Contains(load) && exactType == Pair ? new(load + 1, Next, 0) : null;

        public DelegatePassage? Read(ObjectReplacementMethod method, int load) => Held.TryGetValue(load, out var held) ? held : null;

        public bool Detect(ImmutableArray<ReplaceableAllocation> allocations, IEnumerable<ObjectUse> uses)
        {
            Checked = [.. uses.Select(static use => (use.Load, use.Consumer))];
            return Interrupted;
        }

        bool IObjectFreshnessProver.Proves(ObjectReplacementMethod method, ImmutableArray<ReplaceableAllocation> allocations,
            IReadOnlySet<int> locals, ImmutableArray<ObjectUse> uses)
        {
            Proven = [.. uses.Select(static use => (use.Load, use.Consumer))];
            Made = [.. allocations.Select(static allocation => allocation.Index)];
            return Proves;
        }
    }
}
