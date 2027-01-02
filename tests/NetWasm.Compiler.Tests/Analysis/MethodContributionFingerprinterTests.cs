// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.CalleeFacts;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Generations;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Tests.Analysis.TypeSwitches;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport;

namespace NetWasm.Compiler.Tests.Analysis;

// Each thing a method adds to the program changes its contribution's fingerprint, and what reaches no other method does
// not.
public sealed class MethodContributionFingerprinterTests
{
    private static readonly CliTypeIdentity X = Named("X");
    private static readonly CliTypeIdentity Y = Named("Y");
    private static readonly MethodInstanceModel Callee = Method("Fixture.Target", "Run", 5);
    private static readonly CilOperand Field = new CilOperand.Entity(new(Assembly, 0x04000001));

    private readonly Chains _chains = new();
    private readonly CallerViews _callerViews = new();

    [Fact]
    public void EachFactOfTheMethodCounts()
    {
        var plain = MethodAnalysis();
        Distinct(
        [
            plain,
            .. TypeSwitchGroupFactNamerTests.EachFact().Select(facts => plain with { Instructions = facts }),
            new(plain.Method, plain.Body, [new EntityKey(Assembly, 0x02000009)], [], Facts()) { ReachableRegions = [] },
            new(plain.Method, plain.Body, [], [new(ManagedExceptionKind.InvalidCast, "System.InvalidCastException")], Facts()) { ReachableRegions = [] },
            plain with { RequiredTypes = [Y] },
        ]);
    }

    // The lists are sets: neither an order nor a repetition is a contribution.
    [Fact]
    public void OrderAndRepetitionDoNotCount() => Assert.Equal(
        Of(MethodAnalysis() with { Instructions = Facts() with { Strings = ["a", "b"] } }),
        Of(MethodAnalysis() with { Instructions = Facts() with { Strings = ["b", "a", "b"] } }));

    [Fact]
    public void EachGroupsTypePlaceAndFactsCount() => Distinct(
    [
        MethodAnalysis(),
        MethodAnalysis(Group(X)),
        MethodAnalysis(Group(Y)),
        MethodAnalysis(Group(X), Group(Y)),
        MethodAnalysis(Group(X), Group(Y, parent: 0)),
        MethodAnalysis(Group(X) with { RequiredTypes = [Y] }),
    ]);

    [Fact]
    public void AnAllocationAndAWrittenFieldCount() => Distinct(
    [
        Code(I(0, CilOperation.Return)),
        Code(I(0, CilOperation.NewArray), I(1, CilOperation.Return)),
        Code(I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), I(1, CilOperation.StoreStaticField, Field), I(2, CilOperation.Return)),
    ]);

    // Moving code moves no contribution.
    [Fact]
    public void AnOffsetDoesNotCount() => Assert.Equal(
        Of(Code(I(0, CilOperation.NewArray), I(1, CilOperation.Return))),
        Of(Code(I(0, CilOperation.Nop), I(1, CilOperation.NewArray), I(2, CilOperation.Return))));

    [Fact]
    public void TheConstructorItChainsToCounts()
    {
        var before = Of(MethodAnalysis());
        _chains.Chained = [(0, Callee)];

        Assert.NotEqual(before, Of(MethodAnalysis()));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void WhatItsCallersTookOfItsBodyCounts(ulong upper, ulong lower)
    {
        var before = Of(MethodAnalysis());
        _callerViews.View = new(upper, lower);

        Assert.NotEqual(before, Of(MethodAnalysis()));
    }

    // What a method calls, initializes and allocates where it can return after it decides whether its callers publish
    // roots; the same instruction where it cannot return adds nothing.
    [Theory]
    [InlineData("Call", "instance")]
    [InlineData("CallVirtual", "instance")]
    [InlineData("NewObject", "instance")]
    [InlineData("Call", "entity")]
    [InlineData("CallVirtual", "entity")]
    [InlineData("NewObject", "entity")]
    [InlineData("LoadStaticField", "entity")]
    [InlineData("LoadStaticFieldAddress", "entity")]
    [InlineData("StoreStaticField", "entity")]
    [InlineData("LoadStaticField", "field")]
    [InlineData("LoadStaticFieldAddress", "field")]
    [InlineData("StoreStaticField", "field")]
    [InlineData("NewArray", "none")]
    public void WhatRunsBeforeAReturnCounts(string operation, string operand)
    {
        var instruction = I(0, Enum.Parse<CilOperation>(operation), Operand(operand));

        Assert.NotEqual(Of(Code(instruction, I(1, CilOperation.Throw))), Of(Code(instruction, I(1, CilOperation.Return))));
    }

    [Theory]
    [InlineData("LoadFunction", "instance")]
    [InlineData("LoadTypeToken", "entity")]
    [InlineData("LoadField", "field")]
    public void AnInstructionThatRunsNothingBeforeAReturnDoesNotCount(string operation, string operand)
    {
        var instruction = I(0, Enum.Parse<CilOperation>(operation), Operand(operand));

        Assert.Equal(Of(Code(instruction, I(1, CilOperation.Throw))), Of(Code(instruction, I(1, CilOperation.Return))));
    }

    [Fact]
    public void ReturningAfterARaiseCounts()
    {
        CilExceptionRegion[] handled = [new(CilExceptionRegionKind.Catch, 0, 1, 1, 2, null, null) { CatchTypeIdentity = X }];

        Assert.NotEqual(
            Of(Of([I(0, CilOperation.Throw), I(1, CilOperation.Pop), I(2, CilOperation.Throw)], handled)),
            Of(Of([I(0, CilOperation.Throw), I(1, CilOperation.Pop), I(2, CilOperation.Leave, new CilOperand.BranchTarget(3)), I(3, CilOperation.Return)], handled)));
    }

    // Exception metadata is laid out per region.
    [Fact]
    public void TheShapeOfTheRegionsCounts() => Distinct(
    [
        Regions(),
        Regions(new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 1, 2, 1, null, null)),
        Regions(new CilExceptionRegion(CilExceptionRegionKind.Fault, 0, 1, 2, 1, null, null)),
        Regions(new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 1, 2, 1, null, null) { CatchTypeIdentity = X }),
        Regions(new CilExceptionRegion(CilExceptionRegionKind.Filter, 0, 1, 2, 1, null, 1)),
    ]);

    [Fact]
    public void RejectsAMissingAnalysis() => Assert.Throws<ArgumentNullException>(() => Of(null!));

    private void Distinct(ReachableMethodAnalysis[] analyses) =>
        Assert.Equal(analyses.Length, analyses.Select(Of).Distinct().Count());

    private InputFingerprint Of(ReachableMethodAnalysis analysis) =>
        new MethodContributionFingerprinter(
            new MethodContributionItemReader(new ProgramStringReader(), new FieldWriteFinder(new ControlTargetFinder(), new StoredValueFinder()), new NoTypeFieldInitializers()),
            _chains, new CollectionBehaviorFingerprinter(new CollectionReturnPathAnalyzer(), new UnconditionalSafepointClassifier()),
            new ContributedExceptionRegionReader(), new TypeSwitchGroupFactNamer(), _callerViews).Fingerprint(analysis);

    private static CilOperand? Operand(string kind) => kind switch
    {
        "instance" => new CilOperand.MethodInstance(Callee),
        "entity" => Field,
        "field" => new CilOperand.FieldInstance(new FieldInstanceModel(
            new(new(Assembly, 0x04000001), new(Assembly, 0x02000005), "Value", CliValueKind.I4, true), Y, Y)),
        _ => null,
    };

    private static CilInstruction I(int offset, CilOperation operation, CilOperand? operand = null) => Instruction(offset, operation, operand);

    private static ReachableMethodAnalysis Code(params CilInstruction[] code) => Of(code, []);

    // A protected leave, what a filter ends with where a region has one, and a handler that throws; then the return.
    private static ReachableMethodAnalysis Regions(params CilExceptionRegion[] regions) =>
        Of(
        [
            I(0, CilOperation.Leave, new CilOperand.BranchTarget(3)),
            I(1, regions.Any(region => region.FilterOffset is not null) ? CilOperation.EndFilter : CilOperation.Nop),
            I(2, CilOperation.Throw),
            I(3, CilOperation.Return),
        ], regions);

    private static ReachableMethodAnalysis Of(CilInstruction[] code, CilExceptionRegion[] regions)
    {
        var method = Method("Fixture.Owner", "Resolve", 1);
        return MethodAnalysis() with
        {
            Body = Managed(method, new CilMethodBody(method.Definition, 1, [], [.. code]) { ExceptionRegions = [.. regions] }),
        };
    }

    private sealed class CallerViews : ICallerViewFingerprinter
    {
        public UInt128 View { get; set; }

        public UInt128 Fingerprint(MethodInstanceModel method) => View;
    }

    private sealed class Chains : IYoungConstructorChainReader
    {
        internal (int, MethodInstanceModel)[] Chained { get; set; } = [];

        public IEnumerable<(int Index, MethodInstanceModel Target)> Read(MethodInstanceModel method, CilMethodBody body) => Chained;
    }
}
