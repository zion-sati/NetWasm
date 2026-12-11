// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.CompilerServices;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests;

// The closure builds after the first replay its admissions. A reduction rewrites bodies, and inlining after it can
// move a callee's call into its caller: a method keeps its calls' admissions only where its gated calls (offset and
// declaration) are exactly the first build's; otherwise its calls take their slot use's union.
public sealed class ClosureReceiverFlowReplayTests
{
    private static readonly CliTypeIdentity Sequence = CliTypeIdentity.Named(new("Test"), "Test", "Seq", false);
    private static readonly CliTypeIdentity ArraySeq = CliTypeIdentity.Named(new("Test"), "Test", "ArraySeq", false);
    private static readonly CliTypeIdentity ListSeq = CliTypeIdentity.Named(new("Test"), "Test", "ListSeq", false);
    private static readonly MethodInstanceModel MapToString = Map(CliTypeIdentity.Named(new("Test"), "Test", "Text", false));
    private static readonly MethodInstanceModel MapToNumber = Map(CliTypeIdentity.Named(new("Test"), "Test", "Number", false));

    // The first build: Caller maps to text at 20 (array receivers) and to numbers at 31 (list receivers).
    private static ClosureReceiverFlow.Admissions FirstBuild() => new(
        new Dictionary<DispatchSlot, (HashSet<CliTypeIdentity> Receivers, List<FlowBound> Bounds)>(),
        new Dictionary<string, ClosureReceiverFlow.MethodCalls>
        {
            ["Caller"] = new(
                [(20, MapToString.CanonicalName), (31, MapToNumber.CanonicalName)],
                new Dictionary<string, ReceiverFlowAdmission>
                {
                    ["Caller@20"] = new([ArraySeq], Bounded: false),
                    ["Caller@31"] = new([ListSeq], Bounded: false),
                }),
        });

    [Fact]
    public void AMethodWhoseGatedCallsAreUnchangedKeepsEachCallsAdmission()
    {
        var ledger = new ReachabilityLedger();
        ledger.DispatchDeclarations.Add("Caller@20", Call("Caller", 20, MapToString));
        ledger.DispatchDeclarations.Add("Caller@31", Call("Caller", 31, MapToNumber));
        ledger.DispatchDeclarations.Add("Caller@40", Call("Caller", 40, MapToString, CilOperation.Call));
        ledger.DispatchDeclarations.Add("Other@20", Call("Other", 20, MapToString));

        var sites = ClosureReceiverFlow.Replay(FirstBuild(), static (_, _) => false, ledger, ReceiverFlowDispatchPolicy.EveryVirtualCall, new ReplayedExpansions(verifies: true)).SiteAdmissions();

        Assert.Equal([ArraySeq], sites["Caller@20"].Receivers);
        Assert.Equal([ListSeq], sites["Caller@31"].Receivers);
        Assert.False(sites.ContainsKey("Caller@40"), "a direct call took a generic virtual admission");
        Assert.False(sites.ContainsKey("Other@20"), "a method the first build did not record took an admission");
    }

    [Theory]
    [InlineData("moved")]
    [InlineData("inlined")]
    [InlineData("removed")]
    public void AMethodWhoseGatedCallsChangedTakesItsSlotUsesUnion(string change)
    {
        var ledger = new ReachabilityLedger();
        switch (change)
        {
            case "moved":
                // A reduction removed code before the calls: the text call now sits where the number call was.
                ledger.DispatchDeclarations.Add("Caller@20", Call("Caller", 20, MapToNumber));
                ledger.DispatchDeclarations.Add("Caller@9", Call("Caller", 9, MapToString));
                break;
            case "inlined":
                // A callee's call inlined into the caller, beside the caller's own two.
                ledger.DispatchDeclarations.Add("Caller@20", Call("Caller", 20, MapToString));
                ledger.DispatchDeclarations.Add("Caller@31", Call("Caller", 31, MapToNumber));
                ledger.DispatchDeclarations.Add("Caller@44", Call("Caller", 44, MapToString));
                break;
            default:
                ledger.DispatchDeclarations.Add("Caller@20", Call("Caller", 20, MapToString));
                break;
        }

        var sites = ClosureReceiverFlow.Replay(FirstBuild(), static (_, _) => false, ledger, ReceiverFlowDispatchPolicy.EveryVirtualCall, new ReplayedExpansions(verifies: true)).SiteAdmissions();

        Assert.Empty(sites);
    }

    // A call renamed to a sealed type's override (OneMethodCallProgramReducer) stays at its offset and is the first
    // build's call there: the flow still gates it, and it keeps that call's admission. A rename the call no longer shows
    // (a chain that kept another change, or a later rewrite) matches nothing, and nor does a renamed call that is gone.
    [Theory]
    [InlineData("renamed", true)]
    [InlineData("not taken", true)]
    [InlineData("renamed again", false)]
    [InlineData("gone", false)]
    public void ACallRenamedToItsOneMethodIsTheFirstBuildsCall(string rename, bool kept)
    {
        var sealedMap = Map(CliTypeIdentity.Named(new("Test"), "Test", "SealedText", false));
        var renames = new RenamedCalls();
        var ledger = new ReachabilityLedger();
        ledger.DispatchDeclarations.Add("Caller@31", Call("Caller", 31, MapToNumber));
        MethodInstanceModel? now = rename switch
        {
            "renamed" => sealedMap,
            "not taken" => MapToString,
            "renamed again" => Map(CliTypeIdentity.Named(new("Test"), "Test", "Again", false)),
            _ => null,
        };
        renames.Record("Caller", 20, new("Caller@20", MapToString.CanonicalName, sealedMap.CanonicalName));
        renames.Record("Caller", 20, new("Caller@20", "ignored", "ignored"));
        if (now is not null) ledger.DispatchDeclarations.Add("Caller@20", Call("Caller", 20, now));

        var sites = ClosureReceiverFlow.Replay(FirstBuild(), static (_, _) => false, ledger,
            ReceiverFlowDispatchPolicy.EveryVirtualCall, new ReplayedExpansions(verifies: true), renames).SiteAdmissions();

        if (!kept)
        {
            Assert.Empty(sites);
            return;
        }
        Assert.Equal([ArraySeq], sites["Caller@20"].Receivers);
        Assert.Equal([ListSeq], sites["Caller@31"].Receivers);
        Assert.Null(renames.Of("Other"));
    }

    // A rewritten body the optimizer ran over again, in this build or an earlier one (a later rewrite starts from the
    // optimized body, and need not ask to be optimized again), replays nothing, even where its gated calls are the first
    // build's: optimizing renumbered it, and a callee's inlined call of the same declaration can sit at one of the first
    // build's offsets.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ABodyOptimizedAgainTakesItsSlotUsesUnionEvenWhereItsCallsMatch(bool inThisBuild)
    {
        var ledger = new ReachabilityLedger();
        ledger.DispatchDeclarations.Add("Caller@20", Call("Caller", 20, MapToString));
        ledger.DispatchDeclarations.Add("Caller@31", Call("Caller", 31, MapToNumber));
        if (inThisBuild) ledger.OptimizedAgain.Add("Caller");

        var sites = ClosureReceiverFlow.Replay(FirstBuild(), static (_, _) => false, ledger,
            ReceiverFlowDispatchPolicy.EveryVirtualCall, new ReplayedExpansions(verifies: true),
            optimizedEarlier: inThisBuild ? null : new HashSet<string>(StringComparer.Ordinal) { "Caller" })
            .SiteAdmissions();

        Assert.Empty(sites);
    }

    // A bounded call admits every target of its slot use within its bounds. A reduction that reaches new code adds
    // targets after the first build (the IDynamicInterfaceCastable rewrite's helpers allocate the exceptions its dispatch
    // throws into a catch whose exception the flow bounds), so a replay expands the call's bounds again over its own
    // build's targets; a precise call keeps exactly what reached it, and a target outside the bounds stays out.
    [Fact]
    public void AReplayedBoundedCallAdmitsTheTargetsItsBoundsReachInTheReplayedBuild()
    {
        var bound = FlowBound.Of(Sequence, "exception handler entry");
        var admissions = new ClosureReceiverFlow.Admissions(
            new Dictionary<DispatchSlot, (HashSet<CliTypeIdentity> Receivers, List<FlowBound> Bounds)>(),
            new Dictionary<string, ClosureReceiverFlow.MethodCalls>
            {
                ["Caller"] = new(
                    [(20, MapToString.CanonicalName), (31, MapToNumber.CanonicalName)],
                    new Dictionary<string, ReceiverFlowAdmission>
                    {
                        ["Caller@20"] = new([ArraySeq], Bounded: true),
                        ["Caller@31"] = new([ArraySeq], Bounded: false),
                    },
                    new Dictionary<string, IReadOnlyList<FlowBound>> { ["Caller@20"] = [bound] }),
            });
        var ledger = new ReachabilityLedger();
        ledger.DispatchDeclarations.Add("Caller@20", Call("Caller", 20, MapToString));
        ledger.DispatchDeclarations.Add("Caller@31", Call("Caller", 31, MapToNumber));
        var outside = CliTypeIdentity.Named(new("Test"), "Test", "Unrelated", false);
        foreach (var declaration in new[] { MapToString, MapToNumber })
        {
            ledger.DispatchTargets[new DispatchSlot(CilOperation.CallVirtual, declaration.CanonicalName)] = new()
            {
                [ArraySeq.CanonicalName] = new(ArraySeq, declaration),
                [ListSeq.CanonicalName] = new(ListSeq, declaration),
                [outside.CanonicalName] = new(outside, declaration),
            };
        }

        var sites = ClosureReceiverFlow.Replay(admissions, (receiver, within) => receiver != outside && within == bound, ledger,
            ReceiverFlowDispatchPolicy.EveryVirtualCall, new ReplayedExpansions(verifies: true)).SiteAdmissions();

        Assert.Equal([ArraySeq, ListSeq], sites["Caller@20"].Receivers.OrderBy(static type => type.CanonicalName, StringComparer.Ordinal));
        Assert.True(sites["Caller@20"].Bounded);
        Assert.Equal([ArraySeq], sites["Caller@31"].Receivers);
    }

    [Fact]
    public void ReplayedGateHoldsUnadmittedReceiversOfKnownSlotsAndPassesUnknownSlots()
    {
        var known = new DispatchSlot(CilOperation.CallVirtual, MapToString.CanonicalName);
        var unknown = new DispatchSlot(CilOperation.CallVirtual, MapToNumber.CanonicalName);
        var admissions = new ClosureReceiverFlow.Admissions(
            new Dictionary<DispatchSlot, (HashSet<CliTypeIdentity> Receivers, List<FlowBound> Bounds)>
            {
                [known] = ([ArraySeq], []),
            },
            new Dictionary<string, ClosureReceiverFlow.MethodCalls>());

        var gate = ClosureReceiverFlow.Replay(admissions, static (_, _) => false, new ReachabilityLedger(), ReceiverFlowDispatchPolicy.EveryVirtualCall, new ReplayedExpansions(verifies: true)).Gate;

        Assert.False(gate.Holds(new(known, Call("Caller", 20, MapToString), ArraySeq)));
        Assert.True(gate.Holds(new(known, Call("Caller", 20, MapToString), ListSeq)));
        Assert.False(gate.Holds(new(unknown, Call("Caller", 31, MapToNumber), ListSeq)));
    }

    // A replay admits what the first build's flow followed. Once its closure opens a comparison's group the first build
    // left closed, it reaches code that flow never followed: the gate releases what it held, in filing order, and admits
    // every candidate from then on, and each dispatched call takes its slot use's targets. A group of a type the first
    // build opened changes nothing, and a group that opens after the last settle fails the build.
    [Fact]
    public void AReplayThatOpensAGroupTheFirstBuildLeftClosedPassesEveryCandidate()
    {
        var known = new DispatchSlot(CilOperation.CallVirtual, MapToString.CanonicalName);
        var admissions = new ClosureReceiverFlow.Admissions(
            new Dictionary<DispatchSlot, (HashSet<CliTypeIdentity> Receivers, List<FlowBound> Bounds)>
            {
                [known] = ([ArraySeq], []),
            },
            new Dictionary<string, ClosureReceiverFlow.MethodCalls>());
        var closed = CliTypeIdentity.Named(new("Test"), "Test", "Closed", false);
        var openedBefore = CliTypeIdentity.Named(new("Test"), "Test", "OpenedBefore", false);
        var ledger = new ReachabilityLedger();
        var flow = ClosureReceiverFlow.Replay(admissions, static (_, _) => false, ledger,
            ReceiverFlowDispatchPolicy.EveryVirtualCall, new ReplayedExpansions(verifies: true), closedInFirst: new HashSet<CliTypeIdentity> { closed });
        var held = new DispatchCandidate(known, Call("Caller", 20, MapToString), ListSeq);
        Assert.True(flow.Gate.Holds(held));

        var switches = ledger.TypeSwitches;
        var analyses = new[]
        {
            NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport.MethodAnalysis(1,
                NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport.Group(openedBefore)),
            NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport.MethodAnalysis(2,
                NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport.Group(closed)),
        };
        foreach (var analysis in analyses) switches.File(analysis);
        switches.Open(switches.Methods[analyses[0].Method.CanonicalName], 0);
        Assert.Equal(0, flow.Settle());
        Assert.Empty(ledger.PendingDispatches);

        switches.Open(switches.Methods[analyses[1].Method.CanonicalName], 0);
        var late = Assert.Throws<InvalidOperationException>(() => flow.SiteAdmissions());
        Assert.Contains("the first build left closed after its receiver flow last settled", late.Message, StringComparison.Ordinal);

        Assert.Equal(1, flow.Settle());
        Assert.Equal((known, MapToString.CanonicalName, ListSeq),
            (ledger.PendingDispatches.Peek().Slot, ledger.PendingDispatches.Peek().Declaration.Declaration.CanonicalName,
                ledger.PendingDispatches.Peek().Receiver));
        Assert.False(flow.Gate.Holds(new(known, Call("Caller", 31, MapToString), Sequence)));
        Assert.Equal(0, flow.Settle());
        Assert.Empty(flow.SiteAdmissions());
    }

    // Every virtual call waits for the flow under EveryVirtualCall; under GenericVirtualCalls only one with method
    // arguments does, and a plain virtual or interface call keeps its targets by type.
    [Theory]
    [InlineData(ReceiverFlowDispatchPolicy.GenericVirtualCalls, false)]
    [InlineData(ReceiverFlowDispatchPolicy.EveryVirtualCall, true)]
    public void ThePolicyNamesWhichVirtualCallsTheFlowGates(ReceiverFlowDispatchPolicy policy, bool gatesPlainCalls)
    {
        var plain = new MethodInstanceModel(
            new(new(new("Test"), 0x06000002), new EntityKey(new("Test"), 0x02000001), "Count", false, null!, 0)
            {
                IsVirtual = true,
            },
            Sequence, [], null!);

        Assert.True(ReceiverFlowDispatchGate.Gates(policy, CilOperation.CallVirtual, MapToString, null));
        Assert.Equal(gatesPlainCalls, ReceiverFlowDispatchGate.Gates(policy, CilOperation.CallVirtual, plain, null));
        Assert.False(ReceiverFlowDispatchGate.Gates(policy, CilOperation.Call, MapToString, null));
    }

    // The gate delays a slot use's candidates and must not reorder them: it releases them in the order the closure
    // filed them, across slot uses, as type-based dispatch queues them. The generic cycle cutoff counts on that order.
    [Fact]
    public void TheGateReleasesCandidatesInTheOrderTheClosureFiledThem()
    {
        var gate = new ReceiverFlowDispatchGate(static (_, _) => false, ReceiverFlowDispatchPolicy.EveryVirtualCall);
        var text = new DispatchSlot(CilOperation.CallVirtual, MapToString.CanonicalName);
        var number = new DispatchSlot(CilOperation.CallVirtual, MapToNumber.CanonicalName);
        Assert.True(gate.Holds(new(number, Call("Caller", 31, MapToNumber), ListSeq)));
        Assert.True(gate.Holds(new(text, Call("Caller", 20, MapToString), ListSeq)));
        Assert.True(gate.Holds(new(text, Call("Caller", 20, MapToString), ArraySeq)));
        Assert.True(gate.Holds(new(number, Call("Caller", 31, MapToNumber), ArraySeq)));

        var texts = gate.Admit(text, [ArraySeq, ListSeq], []);
        var numbers = gate.Admit(number, [ArraySeq, ListSeq], []);

        // By name ArraySeq comes first.
        Assert.Equal([ListSeq, ArraySeq], texts.Select(static item => item.Candidate.Receiver));
        Assert.Equal([ListSeq, ArraySeq], numbers.Select(static item => item.Candidate.Receiver));
        Assert.Equal([(number, ListSeq), (text, ListSeq), (text, ArraySeq), (number, ArraySeq)],
            texts.Concat(numbers).OrderBy(static item => item.Order)
                .Select(static item => (item.Candidate.Slot, item.Candidate.Receiver)));
    }

    private static MethodInstanceModel Map(CliTypeIdentity result) => new(
        new(new(new("Test"), 0x06000001), new EntityKey(new("Test"), 0x02000001), "Map", false, null!, 1)
        {
            IsVirtual = true,
        },
        Sequence, [result], null!);

    // A call of a method that is not virtual, or is final, has one target whatever reaches it, so the flow does not
    // gate it; a virtual one, generic or not, waits for the flow.
    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    public void TheFlowGatesOnlyCallsWhoseTargetDependsOnTheReceiver(bool isVirtual, bool isFinal, bool gated)
    {
        var count = new MethodInstanceModel(
            new(new(new("Test"), 0x06000002), new EntityKey(new("Test"), 0x02000001), "Count", false, null!, 0)
            {
                IsVirtual = isVirtual,
                IsFinal = isFinal,
            },
            Sequence, [], null!);

        Assert.Equal(gated, ReceiverFlowDispatchGate.Gates(ReceiverFlowDispatchPolicy.EveryVirtualCall, CilOperation.CallVirtual, count, null));
        // Constrained to a value type, the type picks the implementation.
        Assert.False(ReceiverFlowDispatchGate.Gates(ReceiverFlowDispatchPolicy.EveryVirtualCall, CilOperation.CallVirtual, count,
            CliTypeIdentity.Named(new("Test"), "Test", "Point", true)));
        Assert.False(ReceiverFlowDispatchGate.Gates(ReceiverFlowDispatchPolicy.EveryVirtualCall, CilOperation.Call, count, null));
    }

    // A finished first build keeps what the builds after it replay, not its graph, its gate or its ledger: holding
    // them keeps a whole closure's ledger alive into the next build, beside the program built from its snapshot.
    [Fact]
    public void AFinishedFirstBuildKeepsItsAdmissionsButNotItsLedger()
    {
        var (flow, ledger) = StartFirstBuild();
        Assert.Throws<InvalidOperationException>(flow.Admitted);

        flow.SiteAdmissions();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(ledger.IsAlive, "the finished first build still holds its ledger");
        Assert.NotNull(flow.Admitted());
        Assert.Throws<InvalidOperationException>(() => flow.Gate);
        // A finished build settles nothing more and gives the sites it finished with.
        Assert.Equal(0, flow.Settle());
        Assert.Same(flow.SiteAdmissions(), flow.SiteAdmissions());
    }

    // A qualification build (the receiver flow audit) fails where the closure compiled a method the flow did not reach,
    // so each such path gets modeled; it audits only where the flow gates every virtual call. Any other build has the
    // flow apply that method and settles again.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnAuditedBuildFailsOnAMethodTheFlowDidNotReach(bool audited)
    {
        var ledger = new ReachabilityLedger();
        var body = NetWasm.Compiler.Tests.Analysis.Constants.ConstantArgumentProgramReducerTests.Managed();
        ledger.Methods.Add(body.Method.Definition.Key, body);
        var flow = new ClosureReceiverFlow(Services(new NoIntrinsics()), ledger, null, [], ReachabilityRoots.Empty,
            ReceiverFlowDispatchPolicy.EveryVirtualCall, failOnUnreachedBodies: audited, IgnoredReceiverFlowSummaries.Instance);

        if (!audited)
        {
            Assert.Equal(0, flow.Settle());
            return;
        }
        var error = Assert.Throws<CompilerException>(() => flow.Settle());

        Assert.Contains("the closure compiled 1 methods the flow did not reach", error.Message, StringComparison.Ordinal);
        Assert.Contains(body.Method.CanonicalName, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsAMissingLedgerExportsOrRoots()
    {
        var ledger = new ReachabilityLedger();
        Assert.Throws<ArgumentNullException>(() => new ClosureReceiverFlow(Services(), null!, null, [], ReachabilityRoots.Empty,
            ReceiverFlowDispatchPolicy.EveryVirtualCall, failOnUnreachedBodies: false, IgnoredReceiverFlowSummaries.Instance));
        Assert.Throws<ArgumentNullException>(() => new ReachabilityLedgerFlowView(null!, null, [], ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>(() => new ReachabilityLedgerFlowView(ledger, null, null!, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>(() => new ReachabilityLedgerFlowView(ledger, null, [], null!));
    }

    // A call the ledger, or the finished program, holds no site for has no targets in the view.
    [Fact]
    public void TheViewHasNoTargetsForACallTheLedgerDoesNotDeclare()
    {
        var view = new ReachabilityLedgerFlowView(new ReachabilityLedger(), null, [], ReachabilityRoots.Empty);
        var program = new ReachableProgramFlowView(NetWasm.Compiler.Tests.Analysis.Constants.ConstantArgumentProgramReducerTests.Program(
            NetWasm.Compiler.Tests.Analysis.Constants.ConstantArgumentProgramReducerTests.Managed()), ReachabilityRoots.Empty);

        Assert.False(view.DispatchTargets.TryGetValue("Caller@00000001", out _));
        Assert.False(program.DispatchTargets.TryGetValue("Caller@00000001", out _));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (ClosureReceiverFlow Flow, WeakReference Ledger) StartFirstBuild()
    {
        var ledger = new ReachabilityLedger();
        var flow = new ClosureReceiverFlow(Services(), ledger, null, [], ReachabilityRoots.Empty,
            ReceiverFlowDispatchPolicy.EveryVirtualCall, failOnUnreachedBodies: false, IgnoredReceiverFlowSummaries.Instance);
        return (flow, new WeakReference(ledger));
    }

    private static ReceiverFlowServices Services(IRuntimeIntrinsicRegistry? intrinsics = null) => new(Unused<ICalledMethodResolver>(),
        Unused<ITypeOperandResolver>(), Unused<IFieldRepository>(), Unused<IDelegateTypeRecognizer>(), Unused<IDispatchSiteKeyBuilder>(),
        Unused<ITypeRelationshipClassifier>(), Unused<ITypeRelationshipKeyResolver>(), intrinsics ?? Unused<IRuntimeIntrinsicRegistry>(),
        Unused<IRuntimeWrittenFields>(),
        Unused<IReflectionObjectBounds>(), new TypeNumbering(), Unused<IReceiverFlowFieldLayouts>(),
        Unused<IReceiverFlowInlineArrays>(), Unused<IReceiverFlowBaseTypes>(), Unused<ITypeIdentityResolver>());

    // A build that applies a body asks whether its method is an intrinsic.
    private sealed class NoIntrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return false;
        }
    }

    // A collaborator an empty build never calls.
    private static T Unused<T>() where T : class => DispatchProxy.Create<T, UnexpectedCall>();

    public class UnexpectedCall : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            throw new InvalidOperationException($"an empty build called {targetMethod?.Name}");
    }

    private static DispatchDeclaration Call(string caller, int offset, MethodInstanceModel declaration,
        CilOperation operation = CilOperation.CallVirtual) => new(caller, offset, declaration, operation);
}
