// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

public sealed class MethodFlowContributionRecorderTests
{
    private static readonly InputFingerprint Own = new(1, 2);
    private static readonly InputFingerprint Applied = new(3, 4);
    private static readonly InputFingerprint Summarized = new(5, 6);

    private readonly MethodInstanceModel _applied = Method("Fixture.Owner", "Applied", 1);
    private readonly MethodInstanceModel _unapplied = Method("Fixture.Box", "Unapplied", 2);
    private readonly MethodInstanceModel _gone = Method("Fixture.Owner", "Gone", 3);
    private readonly Flow _flow = new();

    // The engine's own fingerprint where it applied the method, and its summary against the settled program otherwise.
    [Fact]
    public void AddsEachBodysFlowFingerprintToItsContribution()
    {
        _flow.Taken.Add(_applied.CanonicalName, Applied);

        var recorded = Recorder().Record(Program());

        Assert.Equal(MethodFlowContributionRecorder.Combine(Own, Applied), Contribution(recorded, _applied).Fingerprint);
        Assert.Equal(MethodFlowContributionRecorder.Combine(Own, Summarized), Contribution(recorded, _unapplied).Fingerprint);
        Assert.Equal(new MethodContribution(_gone.Definition.Key, Own).Fingerprint, Contribution(recorded, _gone).Fingerprint);
        Assert.Equal([_unapplied.CanonicalName], _flow.Asked);
        Assert.Equal((true, false), (_flow.KnowsTheSite, _flow.KnowsAnotherSite));
    }

    [Fact]
    public void ListsEachBodysDispatchedCallsInOffsetOrder()
    {
        var recorded = Recorder().Record(Program());

        Assert.Equal([new(2, _gone.CanonicalName), new(7, _applied.CanonicalName)], Contribution(recorded, _applied).FlowSites);
        Assert.Empty(Contribution(recorded, _unapplied).FlowSites);
    }

    [Fact]
    public void EitherFingerprintChangesTheCombinedOne()
    {
        InputFingerprint[] combined =
        [
            MethodFlowContributionRecorder.Combine(Own, Applied),
            MethodFlowContributionRecorder.Combine(Applied, Own),
            MethodFlowContributionRecorder.Combine(Own, Summarized),
            MethodFlowContributionRecorder.Combine(Own, new(4, 3)),
        ];

        Assert.Equal(4, combined.Distinct().Count());
    }

    [Fact]
    public void APresetWithoutTheFlowKeepsTheContributions()
    {
        var program = Program();

        Assert.Same(program, new NoMethodFlowContributions().Record(program));
        Assert.Throws<ArgumentNullException>(() => new NoMethodFlowContributions().Record(null!));
    }

    [Fact]
    public void RejectsAMissingProgram() => Assert.Throws<ArgumentNullException>(() => Recorder().Record(null!));

    // A program that keeps no items (an ordinary build's) is given none.
    [Fact]
    public void ListsTheMethodsTheFlowDidNotFollowAmongTheItemsAProgramKeeps()
    {
        _flow.Taken.Add(_applied.CanonicalName, Applied);

        Assert.Empty(Recorder().Record(Program()).Items);
        Assert.Equal([Own, new ProgramItemHasher().Hash(ProgramItemKinds.Unfollowed, _unapplied.CanonicalName)],
            Recorder().Record(Program() with { Items = new HashSet<InputFingerprint> { Own } }).Items);
    }

    private MethodFlowContributionRecorder Recorder() => new(_flow, _flow, new ProgramItemHasher());

    private static MethodContribution Contribution(ReachableProgram program, MethodInstanceModel method) =>
        program.MethodContributions[method.CanonicalName];

    // One plain body and one of a constructed type; a contribution whose body the program no longer has.
    private ReachableProgram Program() => new(_applied.Definition,
        ProgramCollections.DictionaryOf([KeyValuePair.Create(_applied.Definition.Key, Body(_applied))]), [], [], [], [], [], [], [], [], [])
    {
        ConstructedMethods = ProgramCollections.DictionaryOf([KeyValuePair.Create(_unapplied.CanonicalName, Body(_unapplied))]),
        DispatchCallSites = ProgramCollections.DictionaryOf(new[] { Site(7, _applied), Site(2, _gone) }
            .Select(site => KeyValuePair.Create(site.Key, site))),
        MethodContributions = new[] { _applied, _unapplied, _gone }.ToDictionary(method => method.CanonicalName,
            method => new MethodContribution(method.Definition.Key, Own)),
    };

    private DispatchCallSiteModel Site(int offset, MethodInstanceModel declaration) =>
        new(_applied.CanonicalName, offset, declaration, []);

    private static ManagedMethodBody Body(MethodInstanceModel method) => Managed(method,
        new CilMethodBody(method.Definition, 1, [], [new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())]));

    private sealed class Flow : IReceiverFlowFingerprintSource, IReceiverFlowFingerprinter
    {
        public Dictionary<string, InputFingerprint> Taken { get; } = [];

        public IReadOnlyDictionary<string, InputFingerprint> Fingerprints => Taken;

        public List<string> Asked { get; } = [];

        public bool KnowsTheSite { get; private set; }

        public bool KnowsAnotherSite { get; private set; }

        public InputFingerprint Fingerprint(ManagedMethodBody body, Func<string, bool> isDispatchSite)
        {
            Asked.Add(body.Method.CanonicalName);
            KnowsTheSite = isDispatchSite($"{Method("Fixture.Owner", "Applied", 1).CanonicalName}@00000007");
            KnowsAnotherSite = isDispatchSite("Other@00000007");
            return Summarized;
        }
    }
}
