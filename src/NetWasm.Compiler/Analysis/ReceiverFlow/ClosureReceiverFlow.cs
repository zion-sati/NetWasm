// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// The receiver types a dispatched call's flow admitted: those that reached it, and those of its slot use's targets
// within the bounds of what reached it unfollowed (Bounded). Its targets are those of these receivers
// (RECEIVER_TYPE_FLOW_DESIGN.md, steps C and D).
internal sealed record ReceiverFlowAdmission(ImmutableHashSet<CliTypeIdentity> Receivers, bool Bounded);

// Holds a slot use's dispatch candidates until the receiver flow admits the receiver at one of its calls: type-based
// dispatch would reach the slot's method for every receiver its declaring type admits (for LINQ's Select over
// iterators a cross product of sources and selects; for object.ToString every constructed type's override).
internal sealed class ReceiverFlowDispatchGate(
    Func<CliTypeIdentity, FlowBound, bool> within,
    ReceiverFlowDispatchPolicy policy,
    bool passesUnknownSlots = false)
{
    private readonly Func<CliTypeIdentity, FlowBound, bool> _within = within ?? throw new ArgumentNullException(nameof(within));
    // Each held candidate with the order the closure filed it in, which releases keep.
    private readonly Dictionary<DispatchSlot, Dictionary<CliTypeIdentity, (DispatchCandidate Candidate, long Order)>> _held = [];
    private long _filed;
    private readonly Dictionary<DispatchSlot, HashSet<CliTypeIdentity>> _admitted = [];
    // One bound of each conjunction of types: what a bound admits depends on its types alone.
    private readonly Dictionary<DispatchSlot, HashSet<FlowBound>> _bounds = [];
    private bool _passesEverything;

    internal bool Gates(DispatchDeclaration declaration) =>
        Gates(policy, declaration.Operation, declaration.Declaration, declaration.ReceiverBound);

    // Whether a dispatched call of this method waits for the flow, whose targets therefore depend on other methods.
    // A call of a method that is not virtual, or is final, or constrained to a value type (the type picks the
    // implementation, and a value type is no object the flow follows), has one target whatever reaches it: nothing to
    // wait for.
    public static bool Gates(ReceiverFlowDispatchPolicy policy, CilOperation operation, MethodInstanceModel declaration,
        CliTypeIdentity? receiverBound) =>
        policy != ReceiverFlowDispatchPolicy.NoCall &&
        operation == CilOperation.CallVirtual && receiverBound is not { IsValueType: true } &&
        declaration.Definition.IsVirtual && !declaration.Definition.IsFinal &&
        (policy == ReceiverFlowDispatchPolicy.EveryVirtualCall || !declaration.MethodArguments.IsDefaultOrEmpty);

    // Whether the candidate waits for the flow; a candidate the flow already admits does not.
    internal bool Holds(DispatchCandidate candidate)
    {
        if (_passesEverything || !Gates(candidate.Declaration) || Admits(candidate.Slot, candidate.Receiver)) return false;
        // A replayed gate admits by type a slot use the flow never saw.
        if (passesUnknownSlots && !_admitted.ContainsKey(candidate.Slot)) return false;
        if (!_held.TryGetValue(candidate.Slot, out var held)) _held.Add(candidate.Slot, held = []);
        held.TryAdd(candidate.Receiver, (candidate, _filed++));
        return true;
    }

    // The flow admits these receivers and bounds at the slot use: the candidates they release, in the order the closure
    // filed them, each with that order. The gate delays candidates and must not reorder them: the closure files them
    // level by level, as type-based dispatch queues them, and the generic cycle cutoff gives its breadth to the shallow
    // instances that come first (GenericCycleSessionFactory). Released by name, deep instantiations took that breadth.
    internal ImmutableArray<(DispatchCandidate Candidate, long Order)> Admit(DispatchSlot slot,
        IEnumerable<CliTypeIdentity> receivers, IEnumerable<FlowBound> bounds)
    {
        if (!_admitted.TryGetValue(slot, out var admitted)) _admitted.Add(slot, admitted = []);
        if (!_bounds.TryGetValue(slot, out var slotBounds)) _bounds.Add(slot, slotBounds = new(FlowBoundTypesComparer.Instance));
        admitted.UnionWith(receivers);
        slotBounds.UnionWith(bounds);
        if (!_held.TryGetValue(slot, out var held)) return [];
        var released = held.Where(pair => Admits(slot, pair.Key))
            .Select(static pair => pair.Value).OrderBy(static item => item.Order).ToImmutableArray();
        foreach (var item in released) held.Remove(item.Candidate.Receiver);
        return released;
    }

    // With verifies (ClosureReceiverFlow's releases): no candidate the gate holds is one it admits, which a release
    // that passed on less than its calls gained would leave held.
    internal void VerifyHoldsNoneAdmitted()
    {
        foreach (var (slot, held) in _held)
        {
            foreach (var receiver in held.Keys)
            {
                if (Admits(slot, receiver))
                {
                    throw new InvalidOperationException(
                        $"The receiver flow's gate holds a candidate it admits: {receiver.CanonicalName} at {slot.Operation} {slot.Declaration}.");
                }
            }
        }
    }

    // The gate admits every candidate from now on: those it held, in the order the closure filed them.
    internal ImmutableArray<(DispatchCandidate Candidate, long Order)> PassEverything()
    {
        _passesEverything = true;
        var released = _held.Values.SelectMany(static held => held.Values).OrderBy(static item => item.Order).ToImmutableArray();
        _held.Clear();
        return released;
    }

    private bool Admits(DispatchSlot slot, CliTypeIdentity receiver) =>
        _admitted.TryGetValue(slot, out var admitted) && admitted.Contains(receiver) ||
        _bounds.TryGetValue(slot, out var bounds) && bounds.Any(bound => _within(receiver, bound));
}

internal interface IClosureReceiverFlowFactory
{
    // The receiver flow for one closure build.
    ClosureReceiverFlow Create(ReachabilityLedger ledger, MethodDefinitionModel? entryPoint,
        IEnumerable<ProgramExport> exports, ReachabilityRoots roots);
}

// One per compile. The first closure build runs the flow; the builds after it (each reduction round's) replay what it
// admitted. An optimizing reduction only simplifies bodies, so the first build's admissions still cover every
// receiver; a slot use the first build never saw dispatches by type, a method whose calls changed takes what the first
// build admitted at its own calls and its copied-in methods' calls of each declaration (or its slot uses' unions where
// those cannot cover a call), and a bounded call expands its bounds again over each build's targets, which covers the
// receivers a reduction that reaches new code adds (the IDynamicInterfaceCastable rewrite's helpers allocate the
// exceptions their dispatch throws, which reach catch handlers the flow bounds).
// A reduction that passes objects the first build never saw into code it had settled asks for a restart: the next
// build runs the flow again and becomes the one replayed. A restart's flow takes the summaries the flow it replaces made
// of the bodies no reduction rewrote (ReceiverFlowSummaryMemo).
// summaries: told each summary a full flow makes. verifies: each summary a restart takes is checked against a fresh
// one (the compile's VerifyRoundReuse). renames: the calls a reduction renamed to their one method, which a replay
// matches to the first build's calls.
internal sealed class ClosureReceiverFlowFactory(
    ReceiverFlowServices services,
    ReceiverFlowDispatchPolicy policy,
    bool failOnUnreachedBodies,
    IReceiverFlowSummaryObserver summaries,
    ReplayedExpansions expansions,
    RenamedCalls renames,
    ReceiverFlowRestart restart,
    bool verifies = false) : IClosureReceiverFlowFactory
{
    private readonly ReceiverFlowServices _services = services ?? throw new ArgumentNullException(nameof(services));
    private readonly IReceiverFlowSummaryObserver _summaries = summaries ?? throw new ArgumentNullException(nameof(summaries));
    private readonly ReplayedExpansions _expansions = expansions ?? throw new ArgumentNullException(nameof(expansions));
    private readonly RenamedCalls _renames = renames ?? throw new ArgumentNullException(nameof(renames));
    private readonly ReceiverFlowRestart _restart = restart ?? throw new ArgumentNullException(nameof(restart));
    private ClosureReceiverFlow? _first;
    private ClosureReceiverFlow.Admissions? _admissions;
    // The summaries of the last full flow, kept as long as that flow is: a replay summarizes nothing.
    private ReceiverFlowSummaryMemo? _memo;
    // One graph answers every replay's within checks: what a type passes depends only on the compile's type
    // relationships, so the pairs it classified stay valid from one build to the next. A graph per build classified
    // them all again in each build whose slot uses' targets changed. It answers over the first build's pairs
    // (ReceiverFlowServices.Passes).
    private Func<CliTypeIdentity, FlowBound, bool>? _replayWithin;
    // The methods whose rewritten bodies an earlier build optimized again. Their offsets stay renumbered in every later
    // build, also where a later rewrite of the optimized body no longer asks to be optimized again.
    private readonly HashSet<string> _optimizedEarlier = new(StringComparer.Ordinal);
    private ReachabilityLedger? _previous;
    // The types whose comparisons the first build left closed (TypeSwitches.TypeSwitchLedger).
    private IReadOnlySet<CliTypeIdentity> _closedInFirst = ImmutableHashSet<CliTypeIdentity>.Empty;

    public ClosureReceiverFlow Create(ReachabilityLedger ledger, MethodDefinitionModel? entryPoint,
        IEnumerable<ProgramExport> exports, ReachabilityRoots roots)
    {
        if (_previous is not null) _optimizedEarlier.UnionWith(_previous.OptimizedAgain);
        if (_first is not null && _previous is not null) _closedInFirst = _previous.TypeSwitches.Waiting.Keys.ToHashSet();
        _previous = ledger;
        var restarting = _restart.Requested;
        if (restarting)
        {
            _restart.Requested = false;
            _renames.Forget();
            _first = null;
            _admissions = null;
        }
        _restart.Replays = _first is not null || _admissions is not null;
        if (!_restart.Replays)
        {
            _memo = restarting && _memo is not null ? _memo : new ReceiverFlowSummaryMemo(verifies);
            return _first = new ClosureReceiverFlow(_services, ledger, entryPoint, exports, roots, policy,
                failOnUnreachedBodies, _summaries, _memo, _expansions, verifies);
        }
        _memo = null;
        // The first build has finished: keep what it admitted, not its graph.
        if (_first is not null)
        {
            _admissions = _first.Admitted();
            _first = null;
        }
        _replayWithin ??= new ReceiverFlowGraph(_services.Relationships, _services.RelationshipKeys,
            _services.Passes).Within;
        return ClosureReceiverFlow.Replay(_admissions!, _replayWithin, ledger, policy, _expansions, _renames,
            _optimizedEarlier, _closedInFirst);
    }
}

// The receiver flow inside one closure build: at each quiescence the engine settles over the ledger, and the
// candidates its calls admit go back to the closure's queue.
internal sealed class ClosureReceiverFlow
{
    // The engine, the gate and the build's ledger serve the build only: once it has finished (SiteAdmissions), the flow
    // keeps what the builds after it replay, so the first build's graph and ledger are not held into the next build.
    private ReceiverFlowEngine? _engine;
    private ReachabilityLedger? _ledger;
    private ReceiverFlowDispatchGate? _gate;
    private (ProgramDictionary<string, ReceiverFlowAdmission> Sites, Admissions Replay)? _finished;
    // What a replay admits: the first build's slot admissions and call admissions.
    private readonly Dictionary<DispatchSlot, (HashSet<CliTypeIdentity> Receivers, HashSet<FlowBound> Bounds)> _slots = [];
    // What the gated calls gained since the last release, a call the ledger has not declared yet parked until it is.
    private GatedGrowth? _growth;
    private readonly bool _verifiesReleases;
    private readonly IReadOnlyDictionary<string, MethodCalls>? _replayedMethods;
    // A replay's test of a receiver against a bound, for the bounded calls it expands again.
    private readonly Func<CliTypeIdentity, FlowBound, bool>? _replayWithin;
    private readonly ReplayedExpansions? _replayedExpansions;
    // Where a first build keeps its expansions (ReplayedExpansions.Expanded).
    private readonly ReplayedExpansions? _firstExpansions;
    // The build's method instances by canonical name and definitions by key, for the methods made since the first build
    // (StandIn); built when one is first asked for.
    private Dictionary<string, MethodInstanceModel>? _instances;
    private Dictionary<EntityKey, MethodDefinitionModel>? _definitions;
    private readonly RenamedCalls? _renames;
    private readonly IReadOnlySet<string> _optimizedEarlier = ImmutableHashSet<string>.Empty;
    // A replay's types whose comparisons the first build left closed, the groups its closure opened that it has checked,
    // and whether one of them was such a comparison's.
    private readonly IReadOnlySet<CliTypeIdentity> _closedInFirst = ImmutableHashSet<CliTypeIdentity>.Empty;
    private int _openedChecked;
    private bool _passesEverything;

    private readonly bool _failOnUnreachedBodies;

    // failOnUnreachedBodies: a qualification build (the receiver flow audit) fails where the closure compiled a method
    // the flow did not reach, so each such path gets modeled; other builds make those methods boundaries.
    // memo: the summaries the last full flow made (ReceiverFlowSummaryMemo). expansions: the compile's, which keep this
    // build's expansions for the builds after it (ReplayedExpansions). verifies: each release that passed on only what
    // the calls gained is checked against all they admitted (the compile's VerifyRoundReuse).
    public ClosureReceiverFlow(ReceiverFlowServices services, ReachabilityLedger ledger, MethodDefinitionModel? entryPoint,
        IEnumerable<ProgramExport> exports, ReachabilityRoots roots, ReceiverFlowDispatchPolicy policy,
        bool failOnUnreachedBodies, IReceiverFlowSummaryObserver summaries, IReceiverFlowSummaryMemo? memo = null,
        ReplayedExpansions? expansions = null, bool verifies = false)
    {
        _verifiesReleases = verifies;
        ArgumentNullException.ThrowIfNull(services);
        // Only where the flow gates every virtual call does the closure compile nothing the flow did not reach: under
        // generic virtual calls alone, the other calls reach their targets by type, which the flow need not follow.
        _failOnUnreachedBodies = failOnUnreachedBodies && policy == ReceiverFlowDispatchPolicy.EveryVirtualCall;
        _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
        _engine = new ReceiverFlowEngine(services, new ReachabilityLedgerFlowView(ledger, entryPoint, exports, roots),
            summaries, memo ?? NoReceiverFlowSummaryMemo.Instance);
        _gate = new ReceiverFlowDispatchGate(_engine.Graph.Within, policy);
        _firstExpansions = expansions ?? new ReplayedExpansions(verifies: false);
    }

    // A program no call of which waits for the flow (ReceiverFlowDispatchPolicy.NoCall): nothing to follow or admit.
    private ClosureReceiverFlow()
    {
        _gate = new ReceiverFlowDispatchGate(static (_, _) => false, ReceiverFlowDispatchPolicy.NoCall);
        _finished = (ProgramCollections.EmptyDictionary<string, ReceiverFlowAdmission>(),
            new(_slots, ImmutableDictionary<string, MethodCalls>.Empty));
    }

    internal static ClosureReceiverFlow None() => new();

    private ClosureReceiverFlow(Admissions admissions, Func<CliTypeIdentity, FlowBound, bool> within,
        ReachabilityLedger ledger, ReceiverFlowDispatchPolicy policy, ReplayedExpansions expansions, RenamedCalls? renames,
        IReadOnlySet<string>? optimizedEarlier, IReadOnlySet<CliTypeIdentity>? closedInFirst)
    {
        _ledger = ledger;
        _optimizedEarlier = optimizedEarlier ?? _optimizedEarlier;
        _closedInFirst = closedInFirst ?? _closedInFirst;
        _gate = new ReceiverFlowDispatchGate(within, policy, passesUnknownSlots: true);
        foreach (var (slot, (receivers, bounds)) in admissions.Slots) _gate.Admit(slot, receivers, bounds);
        // A call the one-method rewrite renamed to a sealed type's override still waits for the flow, at the override's
        // slot use: one the first build may have seen only at other calls, which admitted no receiver where only null
        // reached them (AppendFormatted<T> over a type whose value is always null). The gate admits there what the first
        // build admitted at the slot use the call named then: that slot use's candidates hold every receiver that reached
        // the call, and the override's are only of its own sealed type, which the rewrite renamed the call for because
        // the call's receivers were of it. A rename keeps callvirt.
        foreach (var call in renames?.All ?? [])
        {
            var named = new DispatchSlot(CilOperation.CallVirtual, call.Declaration);
            if (!admissions.Slots.TryGetValue(named, out var first))
            {
                throw new InvalidOperationException(
                    $"The one-method rewrite renamed {call.Site}, a call of {call.Declaration}, whose slot use the first build kept no admission of.");
            }
            _gate.Admit(new DispatchSlot(CilOperation.CallVirtual, call.Method), first.Receivers, first.Bounds);
        }
        _replayedMethods = admissions.Methods;
        _replayWithin = within;
        _replayedExpansions = expansions;
        _renames = renames;
        expansions.BeginBuild();
    }

    public ReceiverFlowDispatchGate Gate =>
        _gate ?? throw new InvalidOperationException("the receiver flow's build has finished: its gate is released");

    // Read only while a build runs: a finished build's Settle and SiteAdmissions return before they read it.
    private ReachabilityLedger Ledger => _ledger!;

    // What a finished build admitted: by slot use, and for each method its gated calls (offset and declaration) with
    // each call's admission.
    internal sealed record Admissions(
        IReadOnlyDictionary<DispatchSlot, (HashSet<CliTypeIdentity> Receivers, HashSet<FlowBound> Bounds)> Slots,
        IReadOnlyDictionary<string, MethodCalls> Methods);

    // Bounds: each bounded call's bounds, which a replay expands again over its build's targets. Declarations: the
    // sites of the gated calls of each declaration, for a replay of a body whose calls changed (ByDeclaration); a body
    // whose method was recorded without them takes its slot uses' unions there. CallSites: the sites and declarations of
    // the gated calls with each call-site key (DispatchDeclaration.CallSite), for the same replay (ByCallSite).
    internal sealed record MethodCalls(
        ImmutableHashSet<(int Offset, string Declaration)> Calls,
        IReadOnlyDictionary<string, ReceiverFlowAdmission> Sites,
        IReadOnlyDictionary<string, IReadOnlyList<FlowBound>>? Bounds = null,
        IReadOnlyDictionary<string, ImmutableArray<string>>? Declarations = null,
        IReadOnlyDictionary<long, ImmutableArray<(string Site, string Declaration)>>? CallSites = null);

    internal Admissions Admitted() => _finished?.Replay ??
        throw new InvalidOperationException("the receiver flow's first build has not finished: nothing to replay");

    private Admissions ReplayOf(ProgramDictionary<string, ReceiverFlowAdmission> sites,
        Dictionary<string, IReadOnlyList<FlowBound>> siteBounds)
    {
        var methods = new Dictionary<string, MethodCalls>(StringComparer.Ordinal);
        foreach (var group in GatedCalls(Ledger).GroupBy(static call => call.Declaration.Caller, StringComparer.Ordinal))
        {
            methods.Add(group.Key, new(
                group.Select(static call => (call.Declaration.IlOffset, call.Declaration.Declaration.CanonicalName))
                    .ToImmutableHashSet(),
                group.Where(call => sites.ContainsKey(call.Site))
                    .ToDictionary(static call => call.Site, call => sites[call.Site], StringComparer.Ordinal),
                group.Where(call => siteBounds.ContainsKey(call.Site))
                    .ToDictionary(static call => call.Site, call => siteBounds[call.Site], StringComparer.Ordinal),
                group.GroupBy(static call => call.Declaration.Declaration.CanonicalName, StringComparer.Ordinal)
                    .ToDictionary(static calls => calls.Key, static calls => calls.Select(static call => call.Site)
                        .ToImmutableArray(), StringComparer.Ordinal),
                group.Where(static call => call.Declaration.CallSite != 0)
                    .GroupBy(static call => call.Declaration.CallSite)
                    .ToDictionary(static calls => calls.Key, static calls => calls
                        .Select(static call => (call.Site, call.Declaration.Declaration.CanonicalName)).ToImmutableArray())));
        }
        return new(_slots, methods);
    }

    private IEnumerable<(string Site, DispatchDeclaration Declaration)> GatedCalls(ReachabilityLedger ledger) =>
        ledger.DispatchDeclarations.Where(pair => Gate.Gates(pair.Value)).Select(static pair => (pair.Key, pair.Value));

    // A later build's flow: a finished build's admissions, without running the engine again. renames: the calls a
    // reduction renamed since the first build. optimizedEarlier: the methods whose rewritten bodies an earlier build
    // optimized again. closedInFirst: the types whose comparisons the first build left closed.
    public static ClosureReceiverFlow Replay(Admissions admissions, Func<CliTypeIdentity, FlowBound, bool> within,
        ReachabilityLedger ledger, ReceiverFlowDispatchPolicy policy, ReplayedExpansions expansions,
        RenamedCalls? renames = null, IReadOnlySet<string>? optimizedEarlier = null,
        IReadOnlySet<CliTypeIdentity>? closedInFirst = null)
    {
        ArgumentNullException.ThrowIfNull(admissions);
        ArgumentNullException.ThrowIfNull(within);
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(expansions);
        return new ClosureReceiverFlow(admissions, within, ledger, policy, expansions, renames, optimizedEarlier,
            closedInFirst);
    }

    // Settles the flow over what the ledger holds and queues the candidates it admits; the count queued.
    internal int Settle()
    {
        if (_engine is null) return _replayedMethods is null ? 0 : PassEverythingOnceOpened();
        _engine.ReachRoots();
        _engine.Settle();
        var released = Release();
        if (released > 0) return released;
        // Only once the flow releases nothing more has it caught up with the closure: before that, a call that waits
        // for no flow (a final or non-virtual method, a constrained value type) can have the closure compile a callee
        // the flow reaches only after it releases what leads there.
        var unreached = _engine.ReachUnreachedBodies();
        if (unreached.Length == 0) return 0;
        if (_failOnUnreachedBodies)
        {
            throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.CompilerInvariant,
                $"receiver flow audit: the closure compiled {unreached.Length} methods the flow did not reach, " +
                $"by paths it does not model: {string.Join(", ", unreached.Take(8))}"));
        }
        _engine.Settle();
        return Release();
    }

    // A replay whose closure opens a comparison's group the first build left closed reaches code the first build's flow
    // never followed, whose receivers its admissions do not cover: from then on its gate admits every candidate, and
    // each dispatched call takes its slot use's targets (SiteAdmissions). The candidates the gate held are queued; the
    // count queued.
    private int PassEverythingOnceOpened()
    {
        if (_passesEverything || !OpensClosedInFirst()) return 0;
        _passesEverything = true;
        var released = Gate.PassEverything();
        foreach (var (candidate, _) in released)
            Ledger.PendingDispatches.Enqueue((candidate.Slot, candidate.Declaration, candidate.Receiver));
        return released.Length;
    }

    // Whether a group the closure opened since the last look is one of a type whose comparisons the first build left
    // closed.
    private bool OpensClosedInFirst()
    {
        var switches = Ledger.TypeSwitches;
        for (; _openedChecked < switches.Opened.Count; _openedChecked++)
        {
            var (method, group) = switches.Opened[_openedChecked];
            if (_closedInFirst.Contains(switches.Methods[method].Analysis.TypeSwitchGroups[group].Type)) return true;
        }
        return false;
    }

    // Queues the candidates that what the gated calls gained since the last release admits; the count queued. The gate
    // admits by all a slot use has gained and checks a candidate when it is filed, so a slot use none of whose calls
    // gained anything releases nothing new (what passes a bound is the first answer for its pair, ReceiverFlowGraph).
    private int Release()
    {
        var grown = (_growth ??= new GatedGrowth(Classify)).Take(_engine!.TakeGrowth());
        var releases = new List<(DispatchCandidate Candidate, long Order)>();
        // The queue order feeds the program's ids and the generic cycle cutoff: the released candidates go in the order
        // the closure filed them, which is fixed, not in the engine's order, which follows the order it reached methods
        // in and which hashing can change between runs.
        foreach (var (key, (receivers, bounds)) in grown)
        {
            if (!_slots.TryGetValue(key, out var slot)) _slots.Add(key, slot = ([], new(FlowBoundTypesComparer.Instance)));
            slot.Receivers.UnionWith(receivers);
            slot.Bounds.UnionWith(bounds);
            releases.AddRange(Gate.Admit(key, receivers, bounds));
        }
        if (_verifiesReleases) VerifyRelease();
        var released = 0;
        foreach (var (candidate, _) in releases.OrderBy(static item => item.Order))
        {
            Ledger.PendingDispatches.Enqueue((candidate.Slot, candidate.Declaration, candidate.Receiver));
            released++;
        }
        return released;
    }

    // With verifies: what the releases passed on is what every gated call admitted, and the gate holds no candidate
    // that admits.
    private void VerifyRelease()
    {
        VerifyPassedOn(_slots, GatedAdmissions());
        Gate.VerifyHoldsNoneAdmitted();
    }

    // What releases passed on, by slot use, is each slot use's gated calls' receivers and bounds, all of them.
    internal static void VerifyPassedOn(
        IReadOnlyDictionary<DispatchSlot, (HashSet<CliTypeIdentity> Receivers, HashSet<FlowBound> Bounds)> passed,
        IEnumerable<(string Site, DispatchSlot Slot, IReadOnlySet<CliTypeIdentity> Receivers, IReadOnlyList<FlowBound> Bounds)> admissions)
    {
        var expected = new Dictionary<DispatchSlot, (HashSet<CliTypeIdentity> Receivers, HashSet<FlowBound> Bounds)>();
        foreach (var (_, slot, receivers, bounds) in admissions)
        {
            if (!expected.TryGetValue(slot, out var known)) expected.Add(slot, known = ([], new(FlowBoundTypesComparer.Instance)));
            known.Receivers.UnionWith(receivers);
            known.Bounds.UnionWith(bounds);
        }
        if (expected.Count != passed.Count)
        {
            throw new InvalidOperationException(
                $"The receiver flow's releases passed on {passed.Count} slot uses where its gated calls admitted at {expected.Count}.");
        }
        foreach (var (slot, (receivers, bounds)) in expected)
        {
            if (!passed.TryGetValue(slot, out var at) || !at.Receivers.SetEquals(receivers) ||
                !bounds.SetEquals(at.Bounds))
            {
                throw new InvalidOperationException(
                    $"The receiver flow's releases passed on other receivers or bounds than its gated calls admitted at {slot.Operation} {slot.Declaration}.");
            }
        }
    }

    // Every call the flow reports is declared: the view counts a call as a dispatch site only when the ledger declares it
    // or a type switch guards it (Sites), and the flow holds a guarded call until its group opens, which declares it.
    private SiteGating Classify(FlowSite site, out DispatchSlot slot)
    {
        if (_gatedSlots.TryGetValue(site, out slot)) return SiteGating.Gated;
        if (_ungatedSites.Contains(site)) return SiteGating.Ungated;
        var declaration = Ledger.DispatchDeclarations[site.Key];
        if (!Gate.Gates(declaration))
        {
            _ungatedSites.Add(site);
            return SiteGating.Ungated;
        }
        _gatedSlots.Add(site, slot = new DispatchSlot(declaration.Operation, declaration.Declaration.CanonicalName));
        return SiteGating.Gated;
    }

    // Each dispatched call's admission, for the program builder. A replay gives a method's calls the first
    // build's admissions call by call where its gated calls are exactly the first build's (a call renamed to its one
    // method counts as the call it renamed, AsFirstBuilt), and never by offset into a rewritten body the optimizer ran
    // over again: inlining renumbers the whole body and can put a callee's call of the same declaration at one of the
    // first build's offsets, which would take that call's receivers, and a call whose receivers all run one method is
    // called directly, unchecked (ReachableMethodAnalysis.OptimizedAgain; in this build or an earlier one, since a later
    // rewrite starts from the optimized body). A body whose calls changed otherwise takes, for each call that keeps the
    // key of a call the first build recorded for the method, what the first build admitted there (ByCallSite); for each
    // other call, what the first build admitted at every call of its declaration in the body and in the methods it
    // copies in (ByDeclaration); and a loop twin or known-argument copy made since the first build takes its method's
    // records (StandIn): a finalizer whose
    // rewrite folded its event-source checks still calls Dispose(false) on its own type only, where its slot use's
    // targets include a Dispose(bool) specialized for the true its other callers pass. Where the first build's calls
    // cannot cover a call, it takes its slot use's targets (the union the gate admitted). A bounded call admits
    // every target of its slot use within its bounds, and a reduction that reaches new code (the
    // IDynamicInterfaceCastable rewrite's helpers allocate the exceptions its dispatch throws) adds targets after the
    // first build: a replayed bounded call expands its bounds again over the build's targets, as the gate admits them,
    // rather than keep the first build's expansion.
    internal ProgramDictionary<string, ReceiverFlowAdmission> SiteAdmissions()
    {
        if (_replayedMethods is not null && !_passesEverything && OpensClosedInFirst())
        {
            throw new InvalidOperationException(
                "The closure opened a comparison's group the first build left closed after its receiver flow last settled.");
        }
        if (_passesEverything) return ProgramCollections.EmptyDictionary<string, ReceiverFlowAdmission>();
        if (_replayedMethods is not null)
        {
            var replayed = new Dictionary<string, ReceiverFlowAdmission>(StringComparer.Ordinal);
            foreach (var group in GatedCalls(Ledger).GroupBy(static call => call.Declaration.Caller, StringComparer.Ordinal))
            {
                (string Method, MethodCalls Calls)? first = null;
                var optimizedAgain = Ledger.OptimizedAgain.Contains(group.Key) || _optimizedEarlier.Contains(group.Key);
                if (_replayedMethods.TryGetValue(group.Key, out var calls))
                {
                    if (!optimizedAgain && calls.Calls.SetEquals(AsFirstBuilt(group.Key, group)))
                    {
                        foreach (var (site, declaration) in group)
                        {
                            if (calls.Sites.TryGetValue(site, out var admission))
                                replayed.Add(site, Replayed(site, site, declaration, admission, calls));
                        }
                        continue;
                    }
                    first = (group.Key, calls);
                }
                if ((first ?? StandIn(group.Key)) is not { } own) continue;
                // Only the method's own body, as the first build optimized it, has the inlined calls its record has.
                var inlinedKeys = first is not null && !optimizedAgain;
                var sources = Sources(group.Key, own);
                // The calls of one slot use in the body that keep no recorded call's key take one admission.
                var unions = new Dictionary<DispatchSlot, ReceiverFlowAdmission?>();
                foreach (var (site, declaration) in group)
                {
                    if (ByCallSite(group.Key, declaration, own, inlinedKeys) is { } kept)
                    {
                        replayed.Add(site, kept);
                        continue;
                    }
                    if (sources is null) continue;
                    var slot = new DispatchSlot(declaration.Operation, declaration.Declaration.CanonicalName);
                    if (!unions.TryGetValue(slot, out var admission))
                        unions.Add(slot, admission = ByDeclaration(group.Key, declaration, sources));
                    if (admission is not null) replayed.Add(site, admission);
                }
            }
            return ProgramCollections.Adopt(replayed);
        }
        if (_finished is { } finished) return finished.Sites;
        // The sites of one slot use with the same bounds admit the same of its targets: each slot use's expansion by a set
        // of bounds is computed once, and its sites share it wherever what reached them is within it (on the three-app
        // repro at Oz, 155,391 sites had held 92.8 million admitted receivers in about 9,700 distinct sets).
        var expansions = _firstExpansions!;
        expansions.BeginBuild();
        var result = new Dictionary<string, ReceiverFlowAdmission>(StringComparer.Ordinal);
        var siteBounds = new Dictionary<string, IReadOnlyList<FlowBound>>(StringComparer.Ordinal);
        foreach (var (site, slot, receivers, bounds) in GatedAdmissions())
        {
            var admitted = bounds.Count == 0
                ? receivers.ToImmutableHashSet()
                : ReplayedExpansions.Joined(
                    expansions.Expanded(slot, bounds, Ledger.DispatchTargets.GetValueOrDefault(slot), _engine!.Graph.Within),
                    receivers);
            result.Add(site, new ReceiverFlowAdmission(admitted, bounds.Count > 0));
            if (bounds.Count > 0) siteBounds.Add(site, bounds);
        }
        var sites = ProgramCollections.Adopt(result);
        _finished = (sites, ReplayOf(sites, siteBounds));
        _engine = null;
        _gate = null;
        _ledger = null;
        return sites;
    }

    // A first build's admission at a call as this build replays it: a bounded call's bounds are expanded again over this
    // build's targets of the replayed call's slot use. key names the expansion's join (ReplayedExpansions): the site,
    // or the site and the first build's call whose admission it takes.
    private ReceiverFlowAdmission Replayed(string key, string firstSite, DispatchDeclaration declaration,
        ReceiverFlowAdmission admission, MethodCalls first)
    {
        if (!admission.Bounded || first.Bounds is not { } bounded || !bounded.TryGetValue(firstSite, out var bounds))
            return admission;
        var slot = new DispatchSlot(declaration.Operation, declaration.Declaration.CanonicalName);
        return admission with
        {
            Receivers = _replayedExpansions!.Admitted(key, slot, bounds, admission.Receivers,
                Ledger.DispatchTargets.GetValueOrDefault(slot), _replayWithin!),
        };
    }

    // The first build's records of where a changed body's calls can come from: the method's own, and those of each
    // method it copies in now (CilMethodBody.InlinedMethods, which holds what the copies had copied in). A reduction
    // removes, folds and renames calls but makes no new dispatched call, so each gated call of the body is a call of its
    // own or of a method it copies in. Where the first build ran that call, in the method's body or in the body of a
    // method that had copied it in, its record holds what reached the call from every caller: a method the body copies
    // in since the first build was called there, by this method or by one it copies in. A method made since the first
    // build takes the record of the method it stands in for (StandIn). Null where a record lacks the calls by
    // declaration.
    private List<(string Method, MethodCalls Calls)>? Sources(string caller, (string Method, MethodCalls Calls) own)
    {
        if (own.Calls.Declarations is null) return null;
        var sources = new List<(string, MethodCalls)> { own };
        foreach (var method in Ledger.InlinedMethods.GetValueOrDefault(caller) ?? [])
        {
            if ((_replayedMethods!.TryGetValue(method, out var calls) ? (method, calls) : StandIn(method)) is not { } source)
                continue;
            if (source.Calls.Declarations is null) return null;
            sources.Add(source);
        }
        return sources;
    }

    // What a call of a body whose calls changed admits where the method's first-build record holds calls with its key:
    // the union of the first build's admissions at them. A rewrite keeps a call's key (CilInstruction.CallSite) where
    // it renumbers the body (a folded constant return, a spliced branch shape), and a key names one call within the
    // function a method compiles to: each inlined instance of a callee has calls of its own, and the copies the
    // optimizer makes of one call (a loop's versions, a cloned finally) are that call. So the call is one of those the
    // record holds with its key, whose admissions saw every receiver that reaches it. The union over its declaration
    // would also take the receivers of the body's other calls of that declaration: a method that calls set_TwoDigitYearMax
    // on a GregorianCalendar with 2060 and on a calendar that keeps Calendar's setter with 2029 would reach Calendar's
    // setter with 2060, where the constant-argument reduction had specialized it for the 2029 its one caller passed.
    // A call an inlined body brings (an inlined key) answers by its key only in the method's own body that no build
    // optimized again since the first (inlinedKeys). The copies of one call need not share what happens to them later:
    // a terminal continuation's suffix is copied at each return of the callee inlined before it, and a later inlining
    // round may inline one copy and keep another. The calls an inlined copy brings carry keys made from its call's,
    // which a body optimized again would give the kept copy's inlined calls too, with admissions that saw only the
    // other copy's receivers. A body only the reductions rewrote since was not inlined into again (ReachableMethodAnalyzer
    // proves a rewritten body and optimizes only one OptimizesAgain asks for), so every call it has with an inlined key
    // is one the record holds. Taking the union, a method that inlines MethodBase.Invoke(object, object[]) on its own
    // override and on a type that keeps the base's would, once a decided branch renumbered it, reach the override from
    // the other call with the null it passes, where the constant-argument reduction had specialized the override for
    // the object the first call passes. An own call's record holds every copy the first build kept, and a later rewrite
    // starts from that optimized body, so it has no other. A loop twin or known-argument copy (StandIn) was optimized on
    // its own, and answers only its own IL's calls.
    // Null, for the declaration's union, where the call has no key of its own, the record has no call with it, or one
    // of those calls had a declaration the call's does not stand for or had no admission.
    private ReceiverFlowAdmission? ByCallSite(string caller, DispatchDeclaration declaration,
        (string Method, MethodCalls Calls) own, bool inlinedKeys)
    {
        if (declaration.CallSite == 0 || declaration.CallSite < 0 && !inlinedKeys || own.Calls.CallSites is not { } keyed ||
            !keyed.TryGetValue(declaration.CallSite, out var firstCalls))
        {
            return null;
        }
        var names = new HashSet<string>(StringComparer.Ordinal) { declaration.Declaration.CanonicalName };
        Renamed(caller, names);
        Renamed(own.Method, names);
        ImmutableHashSet<CliTypeIdentity>? receivers = null;
        var bounded = false;
        foreach (var (firstSite, firstDeclaration) in firstCalls)
        {
            if (!names.Contains(firstDeclaration) || !own.Calls.Sites.TryGetValue(firstSite, out var admission)) return null;
            // A bounded call's expansion over this slot use is joined under a key of its own, the same in every build.
            if (admission.Bounded && own.Calls.Bounds?.ContainsKey(firstSite) == true)
            {
                admission = Replayed($"{caller}<{declaration.CallSite}<{firstSite}", firstSite, declaration, admission,
                    own.Calls);
            }
            receivers = receivers is null ? admission.Receivers : receivers.Union(admission.Receivers);
            bounded |= admission.Bounded;
        }
        // ReplayOf lists a key only with the calls that have it, so the loop took at least one admission.
        return new ReceiverFlowAdmission(receivers!, bounded);
    }

    // What the calls of one slot use in a body whose calls changed admit: the union of the first build's admissions at
    // every call of its declaration, or of a declaration that the one-method rewrite renamed a call of the body or of a
    // method it copies in from to name it, in the sources. Null, for the slot use's targets, where one of those calls had
    // no admission or none of them is the declaration's.
    private ReceiverFlowAdmission? ByDeclaration(string caller, DispatchDeclaration declaration,
        List<(string Method, MethodCalls Calls)> sources)
    {
        var names = new HashSet<string>(StringComparer.Ordinal) { declaration.Declaration.CanonicalName };
        Renamed(caller, names);
        foreach (var (method, _) in sources) Renamed(method, names);
        ImmutableHashSet<CliTypeIdentity>? receivers = null;
        var bounded = false;
        foreach (var (_, calls) in sources)
        {
            foreach (var name in names)
            {
                if (!calls.Declarations!.TryGetValue(name, out var sites)) continue;
                foreach (var firstSite in sites)
                {
                    if (!calls.Sites.TryGetValue(firstSite, out var admission)) return null;
                    // A bounded call's expansion over this slot use is joined under a key of its own, the same in every
                    // build.
                    if (admission.Bounded && calls.Bounds?.ContainsKey(firstSite) == true)
                    {
                        admission = Replayed($"{caller}<{declaration.Operation}<{declaration.Declaration.CanonicalName}<{firstSite}",
                            firstSite, declaration, admission, calls);
                    }
                    receivers = receivers is null ? admission.Receivers : receivers.Union(admission.Receivers);
                    bounded |= admission.Bounded;
                }
            }
        }
        return receivers is null ? null : new ReceiverFlowAdmission(receivers, bounded);
    }

    // Adds the declarations whose calls in the method the one-method rewrite renamed to name a method of the set.
    private void Renamed(string method, HashSet<string> names)
    {
        if (_renames?.Of(method) is not { } renamed) return;
        foreach (var call in renamed.Values)
        {
            if (names.Contains(call.Method)) names.Add(call.Declaration);
        }
    }

    // The method a method made since the first build stands in for, with the first build's record of it: a loop twin is
    // its method's own body, which only that method calls (LoopTwins), and a known-argument copy is its method compiled
    // with arguments fixed, which only calls that passed them reach. Each call either makes is a call of that method, on
    // receivers that reached it there. Null for any other method, and where the first build kept no record of the method.
    private (string Method, MethodCalls Calls)? StandIn(string method)
    {
        if (_instances is null)
        {
            _instances = new(StringComparer.Ordinal);
            _definitions = [];
            foreach (var body in Ledger.Methods.Values.Concat(Ledger.ConstructedMethods.Values))
            {
                _instances.TryAdd(body.Method.CanonicalName, body.Method);
                _definitions.TryAdd(body.Method.Definition.Key, body.Method.Definition);
            }
        }
        if (!_instances.TryGetValue(method, out var instance)) return null;
        MethodCalls? calls;
        if (instance.Definition.LoopTwinOf is { } twinOf)
        {
            // The twin's method is reached, since it is what calls the twin.
            instance = new MethodInstanceModel(_definitions![twinOf], instance.DeclaringType, instance.MethodArguments, instance.Signature)
            {
                KnownArguments = instance.KnownArguments,
            };
            if (_replayedMethods!.TryGetValue(instance.CanonicalName, out calls)) return (instance.CanonicalName, calls);
        }
        var plain = instance.WithoutKnownArguments().CanonicalName;
        return !string.Equals(plain, method, StringComparison.Ordinal) && _replayedMethods!.TryGetValue(plain, out calls)
            ? (plain, calls)
            : null;
    }

    // A method's gated calls as the first build made them. A call renamed to a sealed type's override (RenamedCalls),
    // which the gate still waits for, is the call it renamed, at its offset. A method that names a final method instead
    // keeps no other gated call (OneMethodCallProgramReducer) and is optimized again, so it replays nothing.
    private IEnumerable<(int Offset, string Declaration)> AsFirstBuilt(string caller,
        IEnumerable<(string Site, DispatchDeclaration Declaration)> gated)
    {
        var renamed = _renames?.Of(caller);
        foreach (var (_, call) in gated)
        {
            var name = call.Declaration.CanonicalName;
            yield return renamed is not null && renamed.TryGetValue(call.IlOffset, out var rename) &&
                string.Equals(rename.Method, name, StringComparison.Ordinal)
                ? (call.IlOffset, rename.Declaration)
                : (call.IlOffset, name);
        }
    }

    // Each gated call's slot use, and the calls not gated, by the engine's site, by reference: every release goes over
    // every dispatched call, and finding a call's declaration by its key and hashing its method's name into a slot use
    // each time was about 1.9 s of the #253 SampleApp's closures on the M3. A call's declaration is the first the ledger
    // filed for its key (DispatchDeclarations only adds), and whether the gate holds a declaration's calls is fixed.
    private readonly Dictionary<FlowSite, DispatchSlot> _gatedSlots = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<FlowSite> _ungatedSites = new(ReferenceEqualityComparer.Instance);

    // The receivers of a slot use's targets within any of the bounds, once per slot use and bounds (Within reads only a
    // bound's types).
    private IEnumerable<(string Site, DispatchSlot Slot, IReadOnlySet<CliTypeIdentity> Receivers,
        IReadOnlyList<FlowBound> Bounds)> GatedAdmissions()
    {
        foreach (var (site, arrived, bounds) in _engine!.Admissions())
        {
            if (Classify(site, out var slot) == SiteGating.Gated) yield return (site.Key, slot, arrived, bounds);
        }
    }
}

// A closure's ledger as the engine reads it, again at each settle.
internal sealed class ReachabilityLedgerFlowView(
    ReachabilityLedger ledger,
    MethodDefinitionModel? entryPoint,
    IEnumerable<ProgramExport> exports,
    ReachabilityRoots roots) : IReceiverFlowProgramView
{
    private readonly ReachabilityLedger _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
    private readonly ImmutableArray<EntityKey> _rootKeys = [
        .. (roots ?? throw new ArgumentNullException(nameof(roots))).Methods,
        .. roots.InvokedMethods,
        .. (exports ?? throw new ArgumentNullException(nameof(exports))).Select(static export => export.Method),
        .. entryPoint is null ? [] : new[] { entryPoint.Key },
    ];
    private readonly LedgerBodies _bodies = new(ledger);
    private readonly ReceiverFlowBodyRoots _bodyRoots = new(ledger.Methods);

    public IEntryLookup<string, ManagedMethodBody> MethodBodies => _bodies;

    public IEnumerable<ManagedMethodBody> Bodies => _bodies.Current.Values;

    public IMembership<string> DispatchSites { get; } = new Sites(ledger);

    public IEntryLookup<string, DispatchTargetList> DispatchTargets { get; } = new Targets(ledger);

    public IEntryLookup<object, IReadOnlyCollection<DispatchTargetModel>> CurrentTargets { get; } = new SlotTargets(ledger);

    public IEnumerable<MethodInstanceModel> Boundaries
    {
        get
        {
            var bodies = _bodies.Current;
            foreach (var method in BodyMethods.Of(_ledger.Methods, _rootKeys)) yield return method;
            foreach (var method in _ledger.NativeCallbacks.Values.Concat(_ledger.MethodDescriptors.Values)
                .Concat(_ledger.Finalizers.Values).Concat(_ledger.SharedObjectDispatch.Values)
                .Concat(_ledger.JavaScriptConversions.Values).Concat(_ledger.StructMarshallingConstructors.Values))
            {
                yield return method;
            }
            foreach (var method in _bodyRoots.Generated(_bodies.Order)) yield return method;
            foreach (var method in BodyMethods.Of(bodies, _ledger.GeneratedCallees)) yield return method;
        }
    }

    // The static and module initializers, and every static constructor: the runtime runs them, with no arguments.
    public IEnumerable<MethodInstanceModel> Entries
    {
        get
        {
            var bodies = _bodies.Current;
            var initializers = _ledger.StaticInitializers.Concat(_ledger.ModuleInitializers);
            foreach (var method in BodyMethods.Of(_ledger.Methods, initializers)) yield return method;
            foreach (var method in BodyMethods.Of(bodies, _ledger.ConstructedStaticInitializers)) yield return method;
            foreach (var method in _bodyRoots.StaticConstructors(_bodies.Order)) yield return method;
        }
    }

    public IEnumerable<MethodInstanceModel> Callables => _ledger.CallableMethods.Values;

    public IEnumerable<CliTypeIdentity> MarshalledStructures =>
        _ledger.StructMarshallingTypes.OrderBy(static type => type.CanonicalName, StringComparer.Ordinal);

    public ReceiverFlowGuards Guards { get; } = new(ledger.TypeSwitches);


    // The ledger's bodies by canonical name, taking in those the closure added since the last look, each as the ledger
    // holds it then. Only those are read: walking both of the ledger's maps whenever either had grown read every body
    // again at each of a closure's receiver flows (about 184,000 bodies, 25 times in each of the issue-253 SampleApp's
    // first two closures).
    private sealed class LedgerBodies(ReachabilityLedger ledger) : IEntryLookup<string, ManagedMethodBody>
    {
        private readonly Dictionary<string, ManagedMethodBody> _bodies = new(StringComparer.Ordinal);
        private readonly List<ManagedMethodBody> _order = [];
        private int _seen;

        // Current's bodies in the order it took them in: new ones only at the end.
        internal IReadOnlyList<ManagedMethodBody> Order
        {
            get
            {
                _ = Current;
                return _order;
            }
        }

        internal IReadOnlyDictionary<string, ManagedMethodBody> Current
        {
            get
            {
                var added = ledger.BodyOrder;
                // A body the ledger holds but BodyOrder does not name (put in a map other than through AddBody) would
                // never be read here.
                if (added.Count != ledger.Methods.Count + ledger.ConstructedMethods.Count)
                {
                    throw new InvalidOperationException(
                        $"The ledger holds {ledger.Methods.Count + ledger.ConstructedMethods.Count} method bodies, " +
                        $"{added.Count} of them added through AddBody.");
                }
                for (; _seen < added.Count; _seen++)
                {
                    var body = ledger.Body(added[_seen]);
                    if (_bodies.TryAdd(body.Method.CanonicalName, body)) _order.Add(body);
                }
                return _bodies;
            }
        }

        public bool TryGetValue(string method, [MaybeNullWhen(false)] out ManagedMethodBody body) =>
            Current.TryGetValue(method, out body);
    }

    // A dispatched call in a group that has not opened is summarized as the dispatch it is once the group opens.
    private sealed class Sites(ReachabilityLedger ledger) : IMembership<string>
    {
        public bool Contains(string key) =>
            ledger.DispatchDeclarations.ContainsKey(key) || ledger.TypeSwitches.GuardedDispatchSites.Contains(key);
    }

    // A call's list is its slot use: the ledger's targets for the slot grow as the closure allocates receivers.
    private sealed class Targets(ReachabilityLedger ledger) : IEntryLookup<string, DispatchTargetList>
    {
        public bool TryGetValue(string key, out DispatchTargetList value)
        {
            if (!ledger.DispatchDeclarations.TryGetValue(key, out var declaration))
            {
                value = default;
                return false;
            }
            var slot = new DispatchSlot(declaration.Operation, declaration.Declaration.CanonicalName);
            value = new(slot, ledger.DispatchTargets.TryGetValue(slot, out var targets) ? targets.Values : []);
            return true;
        }
    }

    private sealed class SlotTargets(ReachabilityLedger ledger) : IEntryLookup<object, IReadOnlyCollection<DispatchTargetModel>>
    {
        public bool TryGetValue(object list, [MaybeNullWhen(false)] out IReadOnlyCollection<DispatchTargetModel> targets)
        {
            if (list is DispatchSlot slot && ledger.DispatchTargets.TryGetValue(slot, out var found))
            {
                targets = found.Values;
                return true;
            }
            targets = null;
            return false;
        }
    }
}
