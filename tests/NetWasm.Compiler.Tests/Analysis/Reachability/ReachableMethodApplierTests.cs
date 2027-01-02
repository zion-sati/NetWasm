// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.Reachability;

public sealed class ReachableMethodApplierTests
{
    private static readonly CliTypeIdentity X = Named("X");

    private readonly ExpansionSession _closure = new();
    private readonly AppliedFacts _facts = new();
    private readonly Recorder _recorder = new();

    [Fact]
    public void AddsWhatTheMethodReaches()
    {
        var failure = _closure.World.Define("System.InvalidCastException");
        _closure.World.Define(RuntimeExceptionGetters.TypeName, 0, "GetInvalidCastException");
        var caught = new EntityKey(failure.Key.Assembly, 0x02000077);
        CilExceptionRegion region = new(CilExceptionRegionKind.Catch, 0, 1, 1, 1, caught, null) { CatchTypeIdentity = X };
        var plain = MethodAnalysis(Group(X));
        var analysis = new ReachableMethodAnalysis(plain.Method, plain.Body, [caught],
            [new(ManagedExceptionKind.InvalidCast, "System.InvalidCastException")], Facts())
        {
            ReachableRegions = [region],
            Contribution = new InputFingerprint(1, 2),
            RequiredTypes = [X],
            TypeSwitchGroups = plain.TypeSwitchGroups,
        };

        Apply(analysis);

        var ledger = _closure.Ledger;
        Assert.Equal([ManagedExceptionKind.InvalidCast], ledger.ImplicitExceptions);
        Assert.Contains(caught, ledger.Types);
        Assert.Equal(2, _facts.Applied.Count);
        Assert.Equal(analysis.ReachableRegions, _facts.Applied[0]);
        Assert.Same(analysis.Instructions, _facts.Applied[1]);
        Assert.Equal((analysis.Method.Definition.Key, new InputFingerprint(1, 2)), (
            ledger.Contributions[analysis.Method.CanonicalName].Definition,
            ledger.Contributions[analysis.Method.CanonicalName].Fingerprint));
        Assert.Same(analysis.Body, ledger.Body(analysis.Method));
        Assert.Equal(["error constructor", "lazy piece", "replaced exceptions"], _recorder.Recorded);
        Assert.Equal([X], ledger.RequiredTypes);
        Assert.True(ledger.TypeSwitches.Waiting.ContainsKey(X));
        Assert.False(ledger.TypeSwitches.Scans);
        Assert.Empty(ledger.OptimizedAgain);
        Assert.Empty(ledger.InlinedMethods);
    }

    [Fact]
    public void ABodyOptimizedAgainAndWhatItCopiedInAreNoted()
    {
        var method = Method("Fixture.Owner", "Run", 1);
        var body = Managed(method, new CilMethodBody(method.Definition, 1, [],
            [new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())])
        { InlinedMethods = ["Fixture.Callee"] });

        Apply(MethodAnalysis(method) with { Body = body, OptimizedAgain = true });

        Assert.Equal([method.CanonicalName], _closure.Ledger.OptimizedAgain);
        Assert.Equal(["Fixture.Callee"], _closure.Ledger.InlinedMethods[method.CanonicalName]);
    }

    // A scan of the type table can make any type's Type object.
    [Fact]
    public void AMethodThatScansTheTypeTableOpensEveryComparison()
    {
        Apply(MethodAnalysis(Method("System.Type", "FindByName", 1)));

        Assert.True(_closure.Ledger.TypeSwitches.Scans);
    }

    // A lookup of an instantiation counts by its calls: one that no call named the definition for is any scan.
    [Theory]
    [InlineData("FindConstructedType", false, true)]
    [InlineData("FindConstructedType", true, false)]
    [InlineData("FindByName", true, true)]
    public void AMethodThatLooksAnInstantiationUpScansUnlessACallNamedItsDefinition(string name, bool named, bool scans)
    {
        if (named) _closure.Ledger.TypeSwitches.LookUp(X);

        Apply(MethodAnalysis(Method("System.Type", name, 1)));

        Assert.Equal(scans, _closure.Ledger.TypeSwitches.Scans);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var applier = Applier();
        Assert.Throws<ArgumentNullException>(() => applier.Apply(null!, MethodAnalysis()));
        Assert.Throws<ArgumentNullException>(() => applier.Apply(_closure.Session, null!));
        Assert.Throws<ArgumentNullException>("replacedExceptions", () => new ReachableMethodApplier(_facts, _recorder, _recorder, _facts, null!));
    }

    private void Apply(ReachableMethodAnalysis analysis) => Applier().Apply(_closure.Session, analysis);

    private ReachableMethodApplier Applier() => new(_facts, _recorder, _recorder, _facts, _recorder);

    private sealed class Recorder : IJavaScriptErrorConstructorRecorder, ILazyPieceStopRecorder, IReplacedExceptionRecorder
    {
        public List<string> Recorded { get; } = [];

        void IJavaScriptErrorConstructorRecorder.Record(ReachabilitySession session, MethodInstanceModel method) =>
            Recorded.Add("error constructor");

        void ILazyPieceStopRecorder.Record(ReachabilitySession session, MethodInstanceModel method) => Recorded.Add("lazy piece");

        void IReplacedExceptionRecorder.Record(ReachabilitySession session, ReachableMethodAnalysis analysis) => Recorded.Add("replaced exceptions");
    }
}
