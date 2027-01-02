// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class ReplaceableObjectPlannerTests
{
    private static readonly ConstructorFieldStore StoresFirst = new(FirstKey, Int32, 0, null);
    private readonly Steps _steps = new();

    private ReplaceableObject? Plan(CilMethodBody body, params CliTypeIdentity[] refused) =>
        new ReplaceableObjectPlanner(_steps, new ObjectCopyReader(), _steps, new InstanceFieldReader(), new FakeFieldClassifier(refused),
                new ObjectUseInterruptionDetector(), _steps)
            .Plan(Facts(body), [Allocation(0, 0, StoresFirst)]);

    private static CilBuilder Made() => new CilBuilder().New(0);

    [Fact]
    public void EveryLoadIsAUseAndEveryFieldHasItsType()
    {
        // 2: the read of Second, 5: a copy, 7: a drop; local 2 holds something else.
        var body = Body(Made().Load(0).Access(CilOperation.LoadField, Second).Op(CilOperation.Pop)
            .Copy(0, 1).Load(1).Op(CilOperation.Pop).Load(2).Op(CilOperation.Pop).Return());
        _steps.Uses[2] = new(2, 3, ObjectUseKind.Read, SecondKey);
        _steps.Uses[5] = new(5, 6, ObjectUseKind.Copy, null);
        _steps.Uses[7] = new(7, 8, ObjectUseKind.Drop, null);

        var plan = Assert.IsType<ReplaceableObject>(Plan(body));

        Assert.Equal([2, 5, 7], plan.Uses.Select(static use => use.Load));
        Assert.Equal(0, Assert.Single(plan.Allocations).Index);
        Assert.Equal([(FirstKey, Int32), (SecondKey, Int64)],
            plan.Fields.OrderBy(static pair => pair.Key.MetadataToken).Select(static pair => (pair.Key, pair.Value)));
        Assert.Equal(plan.Uses, _steps.Proved);
    }

    // The constructor's type for a field stands.
    [Fact]
    public void AFieldsTypeIsRecordedOnce()
    {
        var body = Body(Made().Load(0).Access(CilOperation.LoadField, First with { FieldType = Int64 }).Op(CilOperation.Pop).Return());
        _steps.Uses[2] = new(2, 3, ObjectUseKind.Read, FirstKey);

        Assert.Equal(Int32, Assert.IsType<ReplaceableObject>(Plan(body)).Fields[FirstKey]);
    }

    [Fact]
    public void AFieldALocalCannotStandForKeepsTheObject()
    {
        var body = Body(Made().Load(0).Access(CilOperation.LoadField, Second).Op(CilOperation.Pop).Return());
        _steps.Uses[2] = new(2, 3, ObjectUseKind.Read, SecondKey);

        Assert.Null(Plan(body, Int64));
    }

    [Fact]
    public void AnEscapingLoadKeepsTheObject() => Assert.Null(Plan(Body(Made().Load(0).Op(CilOperation.Pop).Return())));

    [Fact]
    public void AnAddressOfTheLocalKeepsTheObject() =>
        Assert.Null(Plan(Body(Made().Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop).Return())));

    [Fact]
    public void AnotherValueStoredIntoTheLocalKeepsTheObject()
    {
        Assert.Null(Plan(Body(Made().Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 0).Return())));
        // A copy of a local that does not hold the objects.
        Assert.Null(Plan(Body(Made().Copy(2, 0).Return())));
    }

    // try { local 0 = new; } catch { local 1 = local 0; }
    [Fact]
    public void ACopyInAHandlerKeepsTheObject()
    {
        var body = Body(Made().Branch(CilOperation.Leave, "end").Op(CilOperation.Pop).Copy(0, 1).Branch(CilOperation.Leave, "end")
            .Label("end").Return(), new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 3, 3, 4, PairKey, null));
        _steps.Uses[4] = new(4, 5, ObjectUseKind.Copy, null);

        Assert.Null(Plan(body));
        Assert.NotNull(Plan(body with { ExceptionRegions = [] }));
    }

    [Fact]
    public void AnOlderObjectReadKeepsTheObjects()
    {
        _steps.Fresh = false;

        Assert.Null(Plan(Body(Made().Return())));
    }

    // The object is read before its successor is made, and used after.
    [Fact]
    public void AnAllocationBeforeAUseEndsKeepsTheObjects()
    {
        var body = Body(Made().Load(0).New(1).Op(CilOperation.LoadInt32, 1).Access(CilOperation.StoreField, First).Return());
        _steps.Uses[2] = new(2, 6, ObjectUseKind.Write, FirstKey);
        ReplaceableObject? Planned(params ReplaceableAllocation[] allocations) =>
            new ReplaceableObjectPlanner(_steps, new ObjectCopyReader(), _steps, new InstanceFieldReader(), new FakeFieldClassifier(),
                new ObjectUseInterruptionDetector(), _steps).Plan(Facts(body), [.. allocations]);

        Assert.Null(Planned(Allocation(0, 0), Allocation(3, 1)));
    }

    // An argument of the same number is not the local.
    [Fact]
    public void AnArgumentOfTheSameNumberIsNoUse()
    {
        var plan = Plan(Body(Made().Local(CilOperation.LoadArgument, 0).Op(CilOperation.Pop).Return()));

        Assert.Empty(Assert.IsType<ReplaceableObject>(plan).Uses);
    }

    [Fact]
    public void AMissingMethodIsRefused() =>
        Assert.Throws<ArgumentNullException>(() => new ReplaceableObjectPlanner(_steps, new ObjectCopyReader(), _steps,
            new InstanceFieldReader(), new FakeFieldClassifier(), new ObjectUseInterruptionDetector(), _steps).Plan(null!, []));

    // Locals 0 and 1 hold the objects; the uses are the ones given.
    private sealed class Steps : IObjectLocalFinder, IObjectUseReader, IObjectFreshnessProver
    {
        public Dictionary<int, ObjectUse> Uses { get; } = [];

        public bool Fresh { get; set; } = true;

        public ImmutableArray<ObjectUse> Proved { get; private set; }

        public IReadOnlySet<int> Find(ObjectReplacementMethod method, IReadOnlyList<ReplaceableAllocation> allocations) =>
            new HashSet<int> { 0, 1 };

        public ObjectUse? Read(ObjectReplacementMethod method, IReadOnlySet<int> locals, int load) => Uses.GetValueOrDefault(load);

        public bool Proves(ObjectReplacementMethod method, ImmutableArray<ReplaceableAllocation> allocations, IReadOnlySet<int> locals,
            ImmutableArray<ObjectUse> uses)
        {
            Proved = uses;
            return Fresh;
        }
    }
}
