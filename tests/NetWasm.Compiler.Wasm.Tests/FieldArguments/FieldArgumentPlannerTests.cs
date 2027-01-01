// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;

namespace NetWasm.Compiler.Wasm.Tests.FieldArguments;

public sealed class FieldArgumentPlannerTests
{
    private static readonly MethodSignatureModel Signature = new(IntType, [Pair, Pair, Pair]);

    private sealed class Layouts : IFieldArgumentLayoutReader
    {
        public FieldArgumentLayout Read(MethodDefinitionModel definition, MethodSignatureModel signature) =>
            new([-1, -1, -1, 7], ImmutableDictionary<int, FieldArgument>.Empty.Add(0, new(PairShape, 0)).Add(1, new(PairShape, 2)).Add(2, new(PairShape, 4)));
    }

    // Argument 0 is read in place by every kind of use and is confined; argument 1 is read in place and is not; argument 2
    // needs the frame.
    private sealed class Scanner(List<FieldArgumentScan> scans) : IFieldArgumentUseScanner
    {
        public ScannedFieldArgument? Scan(FieldArgumentScan scan, int argument, FieldArgument fieldArgument)
        {
            scans.Add(scan);
            return argument switch
            {
                0 => new(new(
                    [new ForwardedUse(10, new ForwardedCall(11, 1))],
                    [new ReturnedUse(20, 21)],
                    [new StoredUse(30, 31)],
                    [new FieldReadUse(40, [new ParameterFieldLoad(41, 0, CliValueKind.I4), new ParameterFieldLoad(42, 1, CliValueKind.I4)], 2)]), true),
                1 => new(new([], [], [], []), false),
                _ => null,
            };
        }
    }

    private readonly List<FieldArgumentScan> _scans = [];

    private FieldArgumentPlan Plan(StructuredMethod? method = null, IReadOnlySet<int>? laneLocals = null)
    {
        var definition = Definition("Method", Signature);
        return new FieldArgumentPlanner(new Layouts(), new Scanner(_scans)).Plan(
            method ?? Method([], Block(0, Return(90), At(0, CilOperation.Nop))), definition, Signature, PairShape, laneLocals ?? new HashSet<int>(), new HashSet<int>());
    }

    [Fact]
    public void TheArgumentsReadInPlaceAreNoFrameCopy()
    {
        var plan = Plan();

        Assert.Equal([0, 1], plan.InPlace.Keys.Order());
        Assert.Equal([2], plan.Copied.Keys);
        Assert.Equal(new FieldArgument(PairShape, 4), plan.Copied[2]);
        Assert.Equal(new FieldArgument(PairShape, 2), plan.InPlace[1]);
    }

    [Fact]
    public void TheParametersAreTheLayoutsAndTheConfinedArgumentsAreNoRoot()
    {
        var plan = Plan();

        Assert.Equal([-1, -1, -1, 7], plan.ArgumentParameters);
        Assert.Equal([0], plan.Confined);
    }

    [Fact]
    public void EachKindOfUseIsKeyedByWhereItHappensAndNamesItsArgument()
    {
        var plan = Plan();

        Assert.Equal(0, plan.Forwarded[(11, 1)]);
        Assert.Equal(0, plan.Returned[21]);
        Assert.Equal(0, plan.Stored[31]);
        Assert.Equal([10, 20, 30], plan.ForwardedLoads.Order());
        Assert.Equal([40], plan.FieldAddresses);
        Assert.Equal((0, CliValueKind.I4), plan.FieldLoads[41]);
        Assert.Equal((1, CliValueKind.I4), plan.FieldLoads[42]);
    }

    [Fact]
    public void EveryArgumentIsScannedWithTheMethodItsReturnedShapeAndItsLaneLocals()
    {
        var method = Method([], Block(0, Return(90), At(0, CilOperation.Nop)));
        var lanes = new HashSet<int> { 3 };

        Plan(method, lanes);

        Assert.Equal(3, _scans.Count);
        Assert.All(_scans, scan => Assert.Same(method, scan.Method));
        Assert.All(_scans, scan => Assert.Same(lanes, scan.LaneLocals));
        Assert.All(_scans, scan => Assert.Equal(PairShape, scan.ReturnShape));
    }

    [Theory]
    [InlineData(CilExceptionRegionKind.Filter, true)]
    [InlineData(CilExceptionRegionKind.Catch, false)]
    [InlineData(CilExceptionRegionKind.Finally, false)]
    public void AMethodWithAFilterIsScannedAsHavingFilters(CilExceptionRegionKind kind, bool hasFilters)
    {
        Plan(WithGroup(Method([], Block(0, Return(90), At(0, CilOperation.Nop))), kind));

        Assert.All(_scans, scan => Assert.Equal(hasFilters, scan.HasFilters));
    }

    [Fact]
    public void AMethodWithNoExceptionGroupsHasNoFilters()
    {
        Plan();

        Assert.All(_scans, scan => Assert.False(scan.HasFilters));
    }

    [Fact]
    public void RejectsMissingCollaboratorsAndArguments()
    {
        var planner = new FieldArgumentPlanner(new Layouts(), new Scanner(_scans));
        var method = Method([], Block(0, Return(90), At(0, CilOperation.Nop)));
        var definition = Definition("Method", Signature);
        var lanes = new HashSet<int>();

        Assert.Throws<ArgumentNullException>(() => new FieldArgumentPlanner(null!, new Scanner(_scans)));
        Assert.Throws<ArgumentNullException>(() => new FieldArgumentPlanner(new Layouts(), null!));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(null!, definition, Signature, null, lanes, lanes));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(method, null!, Signature, null, lanes, lanes));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(method, definition, null!, null, lanes, lanes));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(method, definition, Signature, null, null!, new HashSet<int>()));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(method, definition, Signature, null, new HashSet<int>(), null!));
    }

    [Fact]
    public void TheFactoryComposesAPlannerThatReadsAnArgumentWhoseFieldIsLoadedInPlace()
    {
        var signature = new MethodSignatureModel(IntType, [Pair]);
        var method = Method([], Block(0, Return(2), Arg(0, CilOperation.LoadArgumentAddress), LoadField(1, "A")));

        var plan = FieldArgumentPlannerFactory.Create(new PairShapes(), new FieldPlaces(), new CallsThatHaveBodies(false), new NoStores())
            .Plan(method, Definition("Method", signature), signature, null, new HashSet<int>(), new HashSet<int>());

        Assert.Equal([0], plan.InPlace.Keys);
        Assert.Equal((0, CliValueKind.I4), plan.FieldLoads[1]);
    }

    private sealed class NoStores : IWholeStoreTypeReader
    {
        public CliTypeIdentity? Read(StructuredMethod method, CilInstruction store, IReadOnlySet<int> ownedStores, IReadOnlySet<int> unframedLocals) => null;
    }
}
