// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// The services the receiver flow engine uses.
internal sealed class ReceiverFlowServices(
    IReceiverFlowBatchSummarizerFactory summarizers,
    IAddressCallClassifier addressCalls,
    IDelegateTypeRecognizer delegates,
    ITypeRelationshipClassifier relationships,
    ITypeRelationshipKeyResolver relationshipKeys,
    IRuntimeIntrinsicRegistry intrinsics,
    TypeNumbering typeNumbering,
    IReceiverFlowFieldLayouts fieldLayouts,
    IReceiverFlowBaseTypes baseTypes,
    IReceiverFlowArgumentTypeReader argumentTypes)
{
    public IReceiverFlowBatchSummarizerFactory Summarizers { get; } = summarizers;
    public IAddressCallClassifier AddressCalls { get; } = addressCalls;
    public IDelegateTypeRecognizer Delegates { get; } = delegates;
    public ITypeRelationshipClassifier Relationships { get; } = relationships;
    public ITypeRelationshipKeyResolver RelationshipKeys { get; } = relationshipKeys;
    public IRuntimeIntrinsicRegistry Intrinsics { get; } = intrinsics;
    public IReceiverFlowFieldLayouts FieldLayouts { get; } = fieldLayouts;
    public IReceiverFlowBaseTypes BaseTypes { get; } = baseTypes;
    public IReceiverFlowArgumentTypeReader ArgumentTypes { get; } = argumentTypes;
    // Whether an object of one type passes a cast to another, as the graphs answer it (ReceiverFlowGraph.Passes), over
    // the classifier's numbering (TypeNumbering). An answer depends only on the compile's type relationships, so the
    // first build's graph and the graph its replays test bounds with share it: a replay finds the pairs the first build
    // answered. With a memo of its own, the replay graph answered each of them again in the second build, most through
    // the key resolver (on the issue-253 three-app at O0, the second build's site admissions took 13.6 s, the first's
    // 3.8 s).
    public TypePairMemo Passes { get; } = new(typeNumbering);
}

// The receiver flow analysis over a program view (RECEIVER_TYPE_FLOW_DESIGN.md, 4): methods join as flow reaches them,
// from the view's boundaries and entries through direct calls, delegates and the targets each dispatched call's
// receivers resolve to. A settle runs to the fixpoint of what the view holds; a closure's view grows, and the next
// settle goes on from there with the same graph.
internal sealed class ReceiverFlowEngine
{
    internal const int MaximumListedSites = 200;
    internal const int MaximumListedWarnings = 50;
    internal const int MaximumListedReceivers = 16;
    internal const int MaximumListedViews = 200;

    // A dispatched call's targets by receiver type, shared by the calls whose target lists are one list (the program
    // builder selects one list per slot use and bound; a closure has one per slot use), and grown as the list grows.
    private sealed class TargetIndex(int number, Func<CliTypeIdentity, FlowBound, bool> within)
    {
        // The receiver types in the order the list gained them, each one's targets, and its place there: its number,
        // which is its number in Calls too.
        private readonly List<CliTypeIdentity> _receivers = [];
        private readonly List<List<DispatchTargetModel>> _targets = [];
        private readonly Dictionary<CliTypeIdentity, int> _numbers = [];

        // The calls by what reached their receivers, numbered by their place in Sites.
        public FlowSiteIndex Calls { get; } = new(within);

        public HashSet<string> Methods { get; } = new(StringComparer.Ordinal);

        private readonly HashSet<(CliTypeIdentity, string)> _known = [];

        public HashSet<object> Lists { get; } = [];

        public List<SiteState> Sites { get; } = [];

        // The hub nodes' owner, and the targets connected to them.
        public string Hub { get; } = $"hub#{number}";

        public HashSet<string> Connected { get; } = new(StringComparer.Ordinal);

        // The target instances Connected has seen, by reference: a dispatch to a list's target from each of its calls
        // finds the target here without reading its name. An instance seen once has its name in Connected.
        public HashSet<MethodInstanceModel> ConnectedInstances { get; } = new(ReferenceEqualityComparer.Instance);

        public int ReceiverCount => _receivers.Count;

        // A list with this many receiver types shares its calls' arguments and results through hub nodes, as the
        // emitter shares their dispatch (SharedDispatchPolicy): each target connects once, not once per call.
        public bool Shared => ReceiverCount >= SharedDispatchPolicy.MinimumTargets;

        public bool HubsMade { get; set; }

        // How many targets each list had when last read: a list read again with no more is skipped.
        public Dictionary<object, int> Seen { get; } = [];

        // The targets the index did not have, added.
        internal List<DispatchTargetModel> Add(IReadOnlyCollection<DispatchTargetModel> targets)
        {
            var added = new List<DispatchTargetModel>();
            foreach (var target in targets)
            {
                if (!_known.Add((target.ReceiverType, target.Method.CanonicalName))) continue;
                if (!_numbers.TryGetValue(target.ReceiverType, out var number))
                {
                    _numbers.Add(target.ReceiverType, number = _receivers.Count);
                    _targets.Add([]);
                    _receivers.Add(target.ReceiverType);
                    Calls.AddReceiver(target.ReceiverType);
                }
                _targets[number].Add(target);
                Methods.Add(target.Method.CanonicalName);
                added.Add(target);
            }
            return added;
        }

        // How many targets of each receiver, by its number, a call that shares the hubs has dispatched to.
        private readonly List<int> _servedThroughHubs = [];

        internal int Number(CliTypeIdentity receiver) => _numbers[receiver];

        internal bool TryNumber(CliTypeIdentity receiver, out int number) => _numbers.TryGetValue(receiver, out number);

        internal CliTypeIdentity Receiver(int number) => _receivers[number];

        // The targets the list has for the receiver of the number.
        internal List<DispatchTargetModel> Targets(int number) => _targets[number];

        // Serves the receiver with its targets, all the list has for it, for the calls that share the hubs; false when
        // an earlier call did. What a dispatch through the hubs does is the program's and the hubs', none of it the
        // call's own, so another call has nothing to add until the receiver gains a target.
        internal bool ServeThroughHubs(int receiver, int targets)
        {
            while (_servedThroughHubs.Count <= receiver) _servedThroughHubs.Add(0);
            if (_servedThroughHubs[receiver] == targets) return false;
            _servedThroughHubs[receiver] = targets;
            return true;
        }

        internal IEnumerable<CliTypeIdentity> Receivers(ReceiverNumberSet numbers) =>
            numbers.Numbers().Select(number => _receivers[number]);
    }

    private sealed class SiteState(FlowSite site, string caller, TargetIndex? index, bool recordsTargets)
    {
        public FlowSite Site { get; } = site;
        public string Caller { get; } = caller;
        public TargetIndex? Index { get; } = index;
        // The call's place among its index's sites.
        public int Position { get; set; }
        // The targets the call reached, by name, for the report only (recordsSiteTargets); null when not recorded.
        public HashSet<string>? Targets { get; } = recordsTargets ? [] : null;
        // The receiver types dispatched for, those that arrived (with a target or not yet), and the bounds of what
        // arrived unfollowed.
        public ReceiverNumberSet Dispatched { get; } = new();
        public HashSet<CliTypeIdentity> Arrived { get; } = [];
        public List<FlowBound> Bounds { get; } = [];
        // What the call gained since a release last took it (TakeGrowth): the types that arrived since, in the order
        // they arrived, and how many of Bounds it took; Grown while it waits among the engine's grown calls.
        public List<CliTypeIdentity>? NewlyArrived { get; set; }
        public int BoundsTaken { get; set; }
        public bool Grown { get; set; }
        // Whether the call goes through its own list's hubs (Share); a call shares no other list's.
        public bool SharesHub { get; set; }
        public HashSet<string> TopBounds { get; } = [];
        public string? TopCause { get; set; }
        public bool IsGenericVirtual => Site.Kind == FlowSiteKind.Dispatch && !Site.Declaration.MethodArguments.IsDefaultOrEmpty;
    }

    private readonly ReceiverFlowServices _services;
    private readonly IReceiverFlowProgramView _view;
    private readonly IReceiverFlowBatchSummarizer _summarizer;
    private readonly HashSet<string> _reached = new(StringComparer.Ordinal);
    // Methods the flow reached before the closure had their bodies (a member descriptor's method, a call the closure
    // has yet to analyze): applied as methods without a body then, and with their bodies once those arrive.
    private readonly Dictionary<string, MethodInstanceModel> _awaitingBodies = new(StringComparer.Ordinal);
    private readonly Queue<MethodInstanceModel> _queue = new();
    // What the code of a comparison's group that has not opened adds, by method and group, and the groups opened that the
    // flow has taken (ReceiverFlowGuards.Opened).
    private readonly Dictionary<(string Method, int Group), Guarded> _held = [];
    private int _openedTaken;
    private readonly HashSet<string> _boundaries = new(StringComparer.Ordinal);
    private readonly HashSet<string> _delegateTargets = new(StringComparer.Ordinal);
    private readonly HashSet<FlowObject.Delegate> _delegateSet = [];
    private readonly List<FlowObject.Delegate> _delegateObjects = [];
    // Delegate targets by delegate type: compatibility is a question of types, asked once per pair.
    private readonly Dictionary<CliTypeIdentity, List<MethodInstanceModel>> _delegateTargetsByType = [];
    // Delegate types by family (generic definition, or the type itself): a delegate is assignable only to a
    // type of its own family, its own or a variant instantiation of it.
    private readonly Dictionary<string, List<CliTypeIdentity>> _delegateTypesByFamily = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<TopInvokeGroup>> _topInvokesByFamily = new(StringComparer.Ordinal);
    // Invokes whose receivers the analysis cannot follow, by bound: each new delegate is tested once per bound.
    private readonly Dictionary<string, TopInvokeGroup> _topInvokes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, FlowBound> _escapedBounds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, SiteState> _sites = new(StringComparer.Ordinal);
    // The dispatched calls that registered or gained receivers or bounds since a release last took them (TakeGrowth).
    private readonly List<SiteState> _grown = [];
    private readonly HashSet<(string Site, string Target)> _connected = [];
    private readonly Dictionary<object, TargetIndex> _indexes = [];
    // Re-typings of references (Unsafe.As<T>(object), As<TFrom, TTo> of two reference types, data read as a
    // reference), for the report's warnings: the flow trusts each one's declared type, so none views anything. The
    // documentation defines no other use: Unsafe.As<T>(o) "is only well-defined if the typical 'safe' casting operation
    // (T)o would have succeeded", As<TFrom, TTo> leaves "the caller's responsibility to ensure that the cast is legal",
    // and the unsafe code guide rules out struct-to-class and class-to-class re-typings that are not legal, while the
    // managed layout of a class, or of a struct holding references, is the runtime's (ManagedObjectLayoutBuilder). A
    // program that reads one type's fields through another has undefined behavior, which desktop .NET's answer does not
    // define either (docs/spec-deviations.md, "Unsafe code outside its documented contract").
    private readonly List<(CliTypeIdentity Type, FlowNodeKey Source)> _reinterpretations = [];
    // Layouts viewed as another type, or around an address that may be offset (RECEIVER_TYPE_FLOW_DESIGN.md, 11.3):
    // the types whose fields are top, those whose derived types' fields are too, the nodes whose addresses may be
    // offset, the locations each by-reference variable was assigned, and the types the program constructs by base.
    private readonly HashSet<(CliTypeIdentity, bool)> _viewed = [];
    private readonly HashSet<CliTypeIdentity> _marshalled = [];
    private readonly Dictionary<CliTypeIdentity, string> _viewedWithDerived = [];
    private readonly List<string> _viewReasons = [];
    private readonly HashSet<FlowNodeKey> _offset = [];
    private readonly HashSet<(CliTypeIdentity Type, CliTypeIdentity Pool, bool Statics)> _pooled = [];
    private readonly HashSet<CliTypeIdentity> _pooledWithDerived = [];
    private readonly Dictionary<FlowNodeKey, List<(FlowNodeKey Location, FlowContainer? Container)>> _locations = [];
    private readonly HashSet<CliTypeIdentity> _constructed = [];
    private readonly Dictionary<CliTypeIdentity, List<CliTypeIdentity>> _constructedByBase = [];
    private readonly DataReferenceBridges _bridges;
    private readonly bool _recordsSiteTargets;
    private readonly Dictionary<MethodInstanceModel, int> _receiverParameters = new(ReferenceEqualityComparer.Instance);

    // summaries: told each summary the flow makes. memo: the summaries the last full flow made,
    // which this one takes where they still hold and adds its own to; the observer was told those already.
    // recordsSiteTargets: whether each call keeps the names of the targets it reached, which only the report reads
    // (Precision, ListedSites). A closure's flow does not keep them: it adds a name per target per dispatched
    // receiver, and on the #253 SampleApp that was about 2.8 s of the closure's main thread.
    public ReceiverFlowEngine(ReceiverFlowServices services, IReceiverFlowProgramView view,
        IReceiverFlowSummaryObserver summaries, IReceiverFlowSummaryMemo memo, bool recordsSiteTargets = false)
    {
        _recordsSiteTargets = recordsSiteTargets;
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _view = view ?? throw new ArgumentNullException(nameof(view));
        _summarizer = services.Summarizers.Create(memo ?? throw new ArgumentNullException(nameof(memo)),
            summaries ?? throw new ArgumentNullException(nameof(summaries)));
        Graph = new ReceiverFlowGraph(services.Relationships, services.RelationshipKeys, services.Passes);
        var escape = Graph.Id(FlowNodeKey.Escape);
        Graph.Watch(escape, Escaped);
        _bridges = new DataReferenceBridges(Graph, services.FieldLayouts, (type, source) => _reinterpretations.Add((type, source)));
    }

    public ReceiverFlowGraph Graph { get; }

    public int MethodCount => _view.Bodies.Count();

    public int ReachedCount => _reached.Count(name => _view.MethodBodies.TryGetValue(name, out _));

    // The view's boundaries and entries, again at each settle: a closure's ledger has more each time (a body's roots
    // once, ReceiverFlowBodyRoots).
    internal void ReachRoots()
    {
        foreach (var method in _view.Boundaries) Boundary(method);
        foreach (var method in _view.Callables) Reach(method);
        foreach (var method in _view.Entries) Reach(method);
        foreach (var type in _view.MarshalledStructures) Marshalled(type);
    }

    // PtrToStructure fills each reference field of a structure it converts with a value of the field's type: a new
    // string or array, or an embedded class it creates by that type (its constructor is a boundary).
    private void Marshalled(CliTypeIdentity type)
    {
        if (!_marshalled.Add(type)) return;
        foreach (var (node, fieldType) in _services.FieldLayouts.ReferenceFields(type))
            Graph.AddTop(Graph.Id(node, fieldType), FlowBound.Of(fieldType, MarshalledCause));
    }

    // The methods the program compiles that the flow has not reached, each made a boundary (unknown parameters
    // within their types), by name in ordinal order: the closure reached them by a path the flow does not model, so
    // a call in them would otherwise wait for receivers that never come.
    internal ImmutableArray<string> ReachUnreachedBodies()
    {
        var made = new List<string>();
        foreach (var body in _view.Bodies.ToArray())
        {
            if (_reached.Contains(body.Method.CanonicalName)) continue;
            Boundary(body.Method);
            made.Add(body.Method.CanonicalName);
        }
        made.Sort(StringComparer.Ordinal);
        return [.. made];
    }

    internal void ReachEverything()
    {
        foreach (var body in _view.Bodies.ToArray())
        {
            if (!_reached.Contains(body.Method.CanonicalName)) Boundary(body.Method);
        }
    }

    internal void Settle()
    {
        RefreshTargets();
        ApplyArrivedBodies();
        ApplyOpenedGroups();
        while (true)
        {
            while (_queue.Count > 0) ApplyQueued();
            Graph.Propagate();
            if (_queue.Count > 0 || Graph.HasPending) continue;
            // A method whose address the program takes other than for a delegate the analysis follows is called
            // with anything.
            var added = false;
            foreach (var method in _view.Callables)
            {
                if (!_delegateTargets.Contains(method.CanonicalName) && !_boundaries.Contains(method.CanonicalName))
                {
                    Boundary(method);
                    added = true;
                }
            }
            if (!added && _queue.Count == 0 && !Graph.HasPending) return;
        }
    }

    internal ImmutableArray<string> UnreachedSample(int count) =>
        [.. _view.Bodies.Select(static body => body.Method.CanonicalName).Where(name => !_reached.Contains(name))
                .Order(StringComparer.Ordinal).Take(count)];

    internal ReceiverFlowPrecision Precision()
    {
        var genericVirtual = new Totals();
        var virtualCalls = new Totals();
        var invokes = new Totals();
        var targetsToday = new HashSet<string>(StringComparer.Ordinal);
        var targetsByFlow = new HashSet<string>(StringComparer.Ordinal);
        var causes = new Dictionary<string, int>(StringComparer.Ordinal);
        var compatibleByType = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var state in _sites.Values)
        {
            if (state.Site.Kind == FlowSiteKind.DelegateInvoke)
            {
                var invoked = state.Site.Declaration.DeclaringType;
                if (!compatibleByType.TryGetValue(invoked.CanonicalName, out var compatible))
                {
                    compatible = _delegateObjects.Count(item => Graph.Passes(item.DelegateType, invoked));
                    compatibleByType.Add(invoked.CanonicalName, compatible);
                }
                invokes.Add(state.TopCause is null, compatible, TargetsOf(state).Count, compatible, TargetsOf(state).Count);
                continue;
            }
            var index = state.Index!;
            var totals = state.IsGenericVirtual ? genericVirtual : virtualCalls;
            totals.Add(state.TopCause is null, index.ReceiverCount, state.Dispatched.Count, index.Methods.Count,
                TargetsOf(state).Count);
            if (!state.IsGenericVirtual) continue;
            targetsToday.UnionWith(index.Methods);
            targetsByFlow.UnionWith(TargetsOf(state));
            if (state.TopCause is { } cause) causes[cause] = causes.GetValueOrDefault(cause) + 1;
        }
        return new ReceiverFlowPrecision(genericVirtual.Build(), virtualCalls.Build(), invokes.Build(),
            targetsToday.Count, targetsByFlow.Count,
            [.. causes.OrderByDescending(static pair => pair.Value).ThenBy(static pair => pair.Key, StringComparer.Ordinal)
                    .Select(static pair => new ReceiverFlowCause(pair.Key, pair.Value))]);
    }

    // The dispatched calls that registered, or gained receiver types or bounds, since this was last asked, each with
    // what it gained: a release passes on only that, where passing every call's whole admission again took each
    // settle as long as all the calls, at every round of every closure (a quarter of a large program's receiver flow,
    // most of it in rounds that found nothing new). A call registers with nothing gained, so it is taken once even
    // if nothing ever reaches it.
    internal List<(FlowSite Site, IReadOnlyList<CliTypeIdentity> Arrived, IReadOnlyList<FlowBound> Bounds)> TakeGrowth()
    {
        var taken = new List<(FlowSite, IReadOnlyList<CliTypeIdentity>, IReadOnlyList<FlowBound>)>(_grown.Count);
        foreach (var state in _grown)
        {
            IReadOnlyList<FlowBound> bounds = state.BoundsTaken == state.Bounds.Count
                ? []
                : state.Bounds.GetRange(state.BoundsTaken, state.Bounds.Count - state.BoundsTaken);
            taken.Add((state.Site, (IReadOnlyList<CliTypeIdentity>?)state.NewlyArrived ?? [], bounds));
            state.NewlyArrived = null;
            state.BoundsTaken = state.Bounds.Count;
            state.Grown = false;
        }
        _grown.Clear();
        return taken;
    }

    private void Grew(SiteState state)
    {
        if (state.Grown) return;
        state.Grown = true;
        _grown.Add(state);
    }

    // For each dispatched call, the receiver types that reached it and the bounds of what reached it unfollowed. A
    // call's site is the same object for the engine's life.
    internal IEnumerable<(FlowSite Site, IReadOnlySet<CliTypeIdentity> Arrived, IReadOnlyList<FlowBound> Bounds)>
        Admissions() =>
        _sites.Values.Where(static state => state.Site.Kind == FlowSiteKind.Dispatch)
            .Select(static state => (state.Site, (IReadOnlySet<CliTypeIdentity>)state.Arrived,
                (IReadOnlyList<FlowBound>)state.Bounds));

    internal ImmutableDictionary<string, ImmutableArray<CliTypeIdentity>> PreciseReceivers() =>
        _sites.Values.Where(static state => state.Site.Kind == FlowSiteKind.Dispatch && state.TopCause is null)
            .ToImmutableDictionary(static state => state.Site.Key,
                static state => state.Index!.Receivers(state.Dispatched)
                    .OrderBy(static type => type.CanonicalName, StringComparer.Ordinal)
                    .ToImmutableArray(), StringComparer.Ordinal);

    // Only the report reads a call's targets, and its engine records them (ReceiverFlowAnalyzer).
    private static HashSet<string> TargetsOf(SiteState state) => state.Targets!;

    internal ImmutableArray<ReceiverFlowBoundedSite> BoundedSites() =>
    [
        .. _sites.Values.Where(static state => state.Site.Kind == FlowSiteKind.Dispatch && state.Bounds.Count != 0)
                .Select(static state => new ReceiverFlowBoundedSite(state.Site.Key, state.Site.Declaration.CanonicalName,
                    [.. state.Bounds.Select(static bound => (bound.Types.IsEmpty
                        ? "any type"
                        : string.Join(", ", bound.Types.Select(static type => type.CanonicalName))) + ": " + bound.Cause)]))
                .OrderBy(static site => site.Site, StringComparer.Ordinal),
        ];

    internal ImmutableArray<ReceiverFlowSite> ListedSites() =>
    [
        .. _sites.Values.Where(static state => state.IsGenericVirtual)
                .Select(static state => new ReceiverFlowSite(state.Site.Key, state.Site.Declaration.CanonicalName,
                    state.Index!.Methods.Count, TargetsOf(state).Count, state.TopCause is null, state.TopCause,
                    [.. state.Index!.Receivers(state.Dispatched).Select(static type => type.CanonicalName)
                        .Order(StringComparer.Ordinal).Take(MaximumListedReceivers)]))
                .OrderByDescending(static site => site.TargetsToday - site.TargetsByFlow)
                .ThenBy(static site => site.Site, StringComparer.Ordinal)
                .Take(MaximumListedSites),
        ];

    // The layouts viewed as another type or around an offset address, each with why, for the report.
    internal ImmutableArray<string> ViewedLayouts() =>
        [.. _viewReasons.Order(StringComparer.Ordinal).Take(MaximumListedViews)];

    // A re-typing whose source the flow finds holding an object that is not a T, or a value it does not follow whose
    // bound admits none, for the report: outside Unsafe.As's documented contract unless the flow is less precise than
    // the program. The flow trusts the declared type there (see _reinterpretations).
    internal ImmutableArray<string> Warnings()
    {
        var warnings = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var (type, source) in _reinterpretations)
        {
            var value = Graph.Value(source);
            foreach (var item in value.Objects)
            {
                if (!Graph.Passes(item.Type, type)) warnings.Add($"Unsafe.As<{type.CanonicalName}> on {item.Type.CanonicalName}");
            }
            foreach (var bound in value.Tops)
            {
                if (!bound.Types.Any(target => Graph.Passes(target, type)))
                    warnings.Add($"Unsafe.As<{type.CanonicalName}> on top ({bound.Cause})");
            }
        }
        return [.. warnings.Take(MaximumListedWarnings)];
    }

    private const string ViewedCause = "a field another type's view, or an offset address, may reach";
    private const string MarshalledCause = "a field PtrToStructure writes";

    // Unsafe's methods that view memory as their type arguments (As<TFrom, TTo> over an address, AsPointer, AsRef
    // of a pointer, Read, Write, Copy, BitCast) view each struct among them as the others. As<TFrom, TTo> of two
    // reference types reads the objects its locations hold as TTo, and what is stored through it lands in locations of
    // TFrom: like Unsafe.As<T>(object), each is trusted to be of the type it is read or stored as, and only recorded
    // for the report. Those that offset an address, or turn it into a pointer, may reach its location's neighbors.
    private void UnsafeAccess(MethodInstanceModel method)
    {
        if (method.DeclaringType.CoreLibFullName != "System.Runtime.CompilerServices.Unsafe" ||
            method.MethodArguments.IsDefaultOrEmpty)
        {
            return;
        }
        var parameters = method.Signature.ParameterSignatureTypes;
        var name = method.Definition.Name;
        var views = name switch
        {
            "As" => method.MethodArguments.Length == 2,
            "AsRef" => parameters[0].Shape == CliTypeShape.UnmanagedPointer,
            "AsPointer" or "Read" or "ReadUnaligned" or "Write" or "WriteUnaligned" or "Copy" or "BitCast" => true,
            _ => false,
        };
        if (views && method.MethodArguments is [var from, var to] && name == "As" && IsReference(from) && IsReference(to))
        {
            if (!from.Equals(to))
            {
                _reinterpretations.Add((to, FlowNodeKey.ReferentRead(ReferentVariable.Parameter, method.CanonicalName, 0)));
                _reinterpretations.Add((from, FlowNodeKey.ReferentWrite(ReferentVariable.Return, method.CanonicalName)));
            }
        }
        // A view between a struct and data counts at the call sites that use its address (AddressCallKind.View).
        else if (views && _services.AddressCalls.Classify(method).Kind != AddressCallKind.View)
        {
            foreach (var argument in method.MethodArguments)
            {
                if (argument.IsValueType) View(argument, $"{name} of {method.CanonicalName}");
            }
        }
        if (name is not ("Add" or "Subtract" or "AddByteOffset" or "SubtractByteOffset" or "AsPointer") &&
            !(name == "As" && method.MethodArguments.Length == 2))
        {
            return;
        }
        for (var argument = 0; argument < parameters.Length; argument++)
        {
            if (parameters[argument].Shape == CliTypeShape.ManagedByReference)
                Offset(FlowNodeKey.ReferentWrite(ReferentVariable.Parameter, method.CanonicalName, argument), null);
        }
    }

    // The type is a class or struct (a view's struct, or an offset field's owner and the classes derived from it), whose
    // own fields are what its memory holds.
    private void View(CliTypeIdentity type, string reason, bool statics = false)
    {
        if (!_viewed.Add((type, statics))) return;
        var fields = _services.FieldLayouts.ReferenceFields(type, statics);
        if (!fields.IsEmpty) _viewReasons.Add((statics ? "statics of " : "") + type.CanonicalName + ": " + reason);
        foreach (var (node, fieldType) in fields)
            Graph.AddTop(Graph.Id(node, fieldType), FlowBound.Of(fieldType, ViewedCause));
    }

    // A type and each type derived from it the program constructs, now or later.
    private void ViewWithDerived(CliTypeIdentity type, string reason)
    {
        View(type, reason);
        if (!_viewedWithDerived.TryAdd(type, reason) || !_constructedByBase.TryGetValue(type, out var derived)) return;
        foreach (var constructed in derived) View(constructed, $"derived from {type.CanonicalName}: {reason}");
    }

    private void Constructed(CliTypeIdentity type)
    {
        if (!_constructed.Add(type)) return;
        foreach (var baseType in _services.BaseTypes.BaseTypes(type))
        {
            if (!_constructedByBase.TryGetValue(baseType, out var derived)) _constructedByBase.Add(baseType, derived = []);
            derived.Add(type);
            if (_viewedWithDerived.TryGetValue(baseType, out var reason))
                View(type, $"derived from {baseType.CanonicalName}: {reason}");
            if (_pooledWithDerived.Contains(baseType)) Pool(type, baseType, statics: false);
        }
    }

    // A type's fields an offset address may reach, and each derived type's the program constructs, now or later.
    private void PoolWithDerived(CliTypeIdentity type)
    {
        Pool(type, type, statics: false);
        if (!_pooledWithDerived.Add(type) || !_constructedByBase.TryGetValue(type, out var derived)) return;
        foreach (var constructed in derived) Pool(constructed, type, statics: false);
    }

    // An offset address stores to and reads from any of the reference fields it may reach, whatever their declared
    // types: they share what each holds. Each field is trusted to hold its declared type, as a re-typing's result is
    // (RECEIVER_TYPE_FLOW_DESIGN.md, 11.5, and _reinterpretations): a value of another type there is the flow's
    // imprecision or a program outside the contract, and views nothing.
    private void Pool(CliTypeIdentity type, CliTypeIdentity pool, bool statics)
    {
        if (!_pooled.Add((type, pool, statics))) return;
        var shared = Graph.Id(new FlowNodeKey(FlowNodeKind.OffsetPool, pool.CanonicalName, 0, statics ? 1 : 0));
        foreach (var (node, fieldType) in _services.FieldLayouts.ReferenceFields(type, statics))
        {
            var field = Graph.Id(node, fieldType);
            Graph.AddEdge(field, shared, []);
            Graph.AddEdge(shared, field, []);
        }
    }

    // An address that may be offset: a field's container's fields are viewed and share what they hold (Pool), and so
    // are those of each location a by-reference variable's offset may reach, through the variables it was assigned to.
    private void Offset(FlowNodeKey node, FlowContainer? container)
    {
        var pending = new Stack<(FlowNodeKey Node, FlowContainer? Container)>();
        pending.Push((node, container));
        while (pending.TryPop(out var item))
        {
            if (item.Container is { Statics: true } statics)
            {
                View(statics.Type, $"offset of {item.Node.Owner}", statics: true);
                Pool(statics.Type, statics.Type, statics: true);
            }
            else if (item.Container is { } instance)
            {
                ViewWithDerived(instance.Type, $"offset of {item.Node.Owner}");
                PoolWithDerived(instance.Type);
            }
            if (!_offset.Add(item.Node) || !_locations.TryGetValue(item.Node, out var locations)) continue;
            foreach (var location in locations) pending.Push(location);
        }
    }

    private void Location(FlowNodeKey variable, FlowNodeKey location, FlowContainer? container)
    {
        if (!_locations.TryGetValue(variable, out var locations)) _locations.Add(variable, locations = []);
        locations.Add((location, container));
        if (_offset.Contains(variable)) Offset(location, container);
    }

    private void Reach(MethodInstanceModel method)
    {
        if (_reached.Add(method.CanonicalName)) _queue.Enqueue(method);
    }

    // A method code the analysis does not see may call: its parameters hold anything of their declared types.
    private void Boundary(MethodInstanceModel method)
    {
        Reach(method);
        if (!_boundaries.Add(method.CanonicalName)) return;
        var count = ArgumentCount(method);
        for (var argument = 0; argument < count; argument++)
        {
            if (ArgumentType(method, argument) is { } type && IsReference(type))
                Graph.AddTop(Parameter(method, argument, type), FlowBound.Of(type, "boundary method's parameter"));
            else if (FlowReferents.ReferenceElement(ArgumentType(method, argument)) is { } element)
                Graph.AddTop(Referent(FlowNodeKey.ReferentRead(ReferentVariable.Parameter, method.CanonicalName, argument), element),
                    FlowBound.Of(element, "boundary method's by-reference parameter"));
        }
        if (FlowReferents.ReferenceElement(method.Signature.ReturnSignatureType) is { } returned)
        {
            Graph.AddTop(Referent(FlowNodeKey.ReferentWrite(ReferentVariable.Return, method.CanonicalName), returned),
                FlowBound.Of(returned, "boundary method's by-reference return"));
        }
    }

    // Applies the methods queued now, in turn. What a body's summary is made from does not change as the others are
    // applied, so the summaries are all made first.
    private void ApplyQueued()
    {
        var methods = _queue.ToArray();
        _queue.Clear();
        var requests = new List<ReceiverFlowSummaryRequest>(methods.Length);
        var hasBody = new bool[methods.Length];
        for (var index = 0; index < methods.Length; index++)
        {
            var name = methods[index].CanonicalName;
            if (!_view.MethodBodies.TryGetValue(name, out var body)) continue;
            hasBody[index] = true;
            requests.Add(new(body, _view.Guards.Offsets(name)));
        }
        var summaries = _summarizer.Summarize(requests, _view.DispatchSites.Contains);
        var applied = 0;
        for (var index = 0; index < methods.Length; index++)
            Apply(methods[index], hasBody[index] ? summaries[applied++] : null);
    }

    // summary: the method's body's, or null where the closure has no body for it.
    private void Apply(MethodInstanceModel method, ReceiverFlowSummary? summary)
    {
        UnsafeAccess(method);
        if (summary is null)
        {
            Bodiless(method);
            if (method.Definition.HasManagedBody) _awaitingBodies.TryAdd(method.CanonicalName, method);
            return;
        }
        // An intrinsic's lowered calls do not run its IL, so its result and what it does with its arguments are
        // unknown, as for a method without a body. The closure still compiles its body where it reached it (a call
        // the emitter does not lower runs it), so the body is applied too, with unknown parameters, and its own
        // calls are followed.
        if (_services.Intrinsics.TryGetIntrinsic(method.Definition.Key, out _))
        {
            Bodiless(method);
            Boundary(method);
        }
        foreach (var edge in summary.Edges)
        {
            if (edge.Source is FlowSource.Object { Value: FlowObject.Delegate created }) Created(created);
            else if (edge.Source is FlowSource.Object { Value: FlowObject.Exact exact }) Constructed(exact.Value);
            Graph.Apply(edge);
        }
        foreach (var allocated in summary.Allocated) Constructed(allocated);
        foreach (var site in summary.Sites) Register(site, method.CanonicalName);
        foreach (var reached in summary.Reached) Reach(reached);
        foreach (var escaped in summary.AddressEscapes) Boundary(escaped);
        Hold(method.CanonicalName, summary);
        _reinterpretations.AddRange(summary.Reinterpretations);
        foreach (var viewed in summary.Views) View(viewed, $"pointer in {method.CanonicalName}");
        foreach (var retyping in summary.Retypings) _bridges.Retyped(retyping);
        foreach (var (variable, location, container) in summary.Locations) Location(variable, location, container);
        foreach (var (node, container) in summary.Offsets) Offset(node, container);
        if (method.Definition.IsRuntimeAsync && IsReference(method.Signature.ReturnSignatureType))
        {
            var task = method.Signature.ReturnSignatureType;
            Graph.AddTop(Graph.Id(new FlowNodeKey(FlowNodeKind.Return, method.CanonicalName), task),
                FlowBound.Of(task, "runtime-async method's task"));
        }
    }

    // A method without an IL body returns what the analysis cannot follow; a delegate it is given, or anything a
    // native import is given, may be called where the analysis does not see.
    private void Bodiless(MethodInstanceModel method)
    {
        var returned = method.Signature.ReturnSignatureType;
        if (IsReference(returned))
        {
            Graph.AddTop(Graph.Id(new FlowNodeKey(FlowNodeKind.Return, method.CanonicalName), returned),
                FlowBound.Of(returned, "method without an IL body"));
        }
        var definition = method.Definition;
        RuntimeIntrinsic? intrinsic = _services.Intrinsics.TryGetIntrinsic(definition.Key, out var known) ? known : null;
        var native = definition.NativeImport is not null || definition.UnboundNativeImport is not null ||
            definition.JSImport is not null || definition.WitImport is not null || intrinsic is not null;
        // Code outside the program may also offset a by-reference parameter's address to the location's neighbors.
        var foreign = !definition.HasManagedBody || definition.NativeImport is not null ||
            definition.UnboundNativeImport is not null || definition.JSImport is not null || definition.WitImport is not null;
        var escape = Graph.Id(FlowNodeKey.Escape);
        var count = ArgumentCount(method);
        // Unsafe.NullRef's location holds nothing: a load through it throws, and nothing is stored there.
        var returnsGiven = returned.Shape == CliTypeShape.ManagedByReference && intrinsic != RuntimeIntrinsic.UnsafeNullRef;
        var location = returnsGiven ? FlowReferents.ReferenceElement(returned) : null;
        var returnedWrite = FlowNodeKey.ReferentWrite(ReferentVariable.Return, method.CanonicalName);
        // Unsafe's address computations (As, AsRef, Add, AddByteOffset) store nothing themselves: what their caller
        // stores through a returned location of references reaches the given locations below. Through one of data (a
        // location of references re-typed as bytes) the stores are not followed, so the given locations hold anything
        // of their type.
        var storesNothing = location is not null && intrinsic is RuntimeIntrinsic.UnsafeAs or
            RuntimeIntrinsic.UnsafeAsRefManaged or RuntimeIntrinsic.UnsafeAdd or RuntimeIntrinsic.UnsafeAddByteOffset;
        var returnedRead = FlowNodeKey.ReferentRead(ReferentVariable.Return, method.CanonicalName);
        if (location is not null)
        {
            Graph.AddTop(Referent(returnedRead, location),
                FlowBound.Of(location, "method without an IL body returns by reference"));
        }
        // Unsafe.Add and AddByteOffset return an address the given one is offset to: what is read through it is what the
        // given address's locations hold, which shares what their neighbors hold (Pool watches each against its type).
        if (location is not null && intrinsic is RuntimeIntrinsic.UnsafeAdd or RuntimeIntrinsic.UnsafeAddByteOffset &&
            FlowReferents.ReferenceElement(ArgumentType(method, 0)) is { } given)
        {
            Graph.AddEdge(Referent(FlowNodeKey.ReferentRead(ReferentVariable.Parameter, method.CanonicalName, 0), given),
                Referent(returnedRead, location), []);
        }
        for (var argument = 0; argument < count; argument++)
        {
            var type = ArgumentType(method, argument);
            if (type is not null && IsReference(type) && (native || _services.Delegates.Recognize(type)))
                Graph.AddEdge(Parameter(method, argument, type), escape, []);
            if (type is not { Shape: CliTypeShape.ManagedByReference }) continue;
            var write = FlowNodeKey.ReferentWrite(ReferentVariable.Parameter, method.CanonicalName, argument);
            if (foreign) Offset(write, null);
            var element = FlowReferents.ReferenceElement(type);
            // The reference it returns may be one it was given (Unsafe.AsRef, Add, As): what is stored through it
            // reaches the parameter's locations, and an offset of it may reach their neighbors.
            if (returnsGiven)
            {
                Location(returnedWrite, write, null);
                if (location is not null && element is not null)
                    Graph.AddEdge(Referent(returnedWrite, location), Referent(write, element), []);
            }
            if (element is null) continue;
            if (!storesNothing)
            {
                Graph.AddTop(Referent(write, element),
                    FlowBound.Of(element, "method without an IL body stores through a by-reference parameter"));
            }
            if (native || _services.Delegates.Recognize(element))
            {
                Graph.AddEdge(Referent(FlowNodeKey.ReferentRead(ReferentVariable.Parameter, method.CanonicalName, argument),
                    element), escape, []);
            }
        }
    }

    // Each site once: a method's body is applied once, and its sites are its calls, each at its own offset. A dispatch
    // site is one the view gives targets for (the summarizer asks the same view).
    private void Register(FlowSite site, string caller)
    {
        TargetIndex? index = null;
        if (site.Kind == FlowSiteKind.Dispatch)
        {
            var (list, targets) = _view.DispatchTargets.Required(site.Key);
            if (!_indexes.TryGetValue(list, out index))
            {
                index = new TargetIndex(_indexes.Count, Graph.Within);
                _indexes.Add(list, index);
            }
            // A list the index has read is read again only when it grew, which happens between settles, and each
            // settle refreshes the grown lists before it applies a body; many calls share one list.
            if (!index.Seen.TryGetValue(list, out var seen) || seen != targets.Count)
            {
                index.Add(targets);
                index.Lists.Add(list);
                index.Seen[list] = targets.Count;
            }
        }
        var state = new SiteState(site, caller, index, _recordsSiteTargets);
        _sites.Add(site.Key, state);
        var receiver = Graph.Id(new FlowNodeKey(FlowNodeKind.Receiver, site.Key), site.Declaration.DeclaringType);
        if (site.Kind == FlowSiteKind.Dispatch)
        {
            state.Position = index!.Sites.Count;
            index.Sites.Add(state);
            if (index.Shared) Share(index, state);
            Grew(state);
            Graph.Watch(receiver, (item, bound) =>
            {
                if (item is not null)
                {
                    if (state.Arrived.Add(item.Type))
                    {
                        index.Calls.Arrived(state.Position, item.Type);
                        (state.NewlyArrived ??= []).Add(item.Type);
                        Grew(state);
                    }
                    if (index.TryNumber(item.Type, out var arrived)) Dispatch(state, arrived, index.Targets(arrived));
                }
                if (bound is null) return;
                state.TopCause ??= bound.Cause;
                state.Bounds.Add(bound);
                Grew(state);
                // The list's other receivers within the bound, in the order the list gained them.
                foreach (var number in index.Calls.Bounded(state.Position, bound, state.Dispatched))
                    Dispatch(state, number, index.Targets(number));
            });
            return;
        }
        // A delegate of a type the invoke's does not admit reaches it only as another type's view (an offset address
        // pools a container's fields, Unsafe.As re-types a reference): its target's parameters need not line up with
        // the invoke's arguments, so it is an invoke of a delegate the analysis does not follow.
        Graph.Watch(receiver, (item, bound) =>
        {
            if (item is FlowObject.Delegate known && Graph.Passes(known.DelegateType, state.Site.Declaration.DeclaringType))
                Invoke(state, known.Target);
            else if (item is FlowObject.Delegate confused)
                TopInvoke(state, FlowBound.Of(confused.DelegateType, "delegate of a type the invoke's does not admit"));
            else if (item is not null) TopInvoke(state, FlowBound.Of(item.Type, "delegate the analysis did not see made"));
            if (bound is not null) TopInvoke(state, bound);
        });
    }

    // A call, reached method or escaping address in the code a comparison guards joins the flow once the comparison's
    // group opens: the closure adds nothing of that code before (TypeSwitches.TypeSwitchLedger), so the flow would
    // otherwise take the call for one of a method without a body. Its edges and allocations join at once; they only widen.
    private void Hold(string method, ReceiverFlowSummary summary)
    {
        if (summary.GuardedSites.IsEmpty && summary.GuardedReached.IsEmpty && summary.GuardedEscapes.IsEmpty) return;
        var guards = _view.Guards;
        foreach (var (group, site) in summary.GuardedSites)
        {
            if (guards.IsOpen(method, group)) Register(site, method);
            else Held(method, group).Sites.Add(site);
        }
        foreach (var (group, reached) in summary.GuardedReached)
        {
            if (guards.IsOpen(method, group)) Reach(reached);
            else Held(method, group).Reached.Add(reached);
        }
        foreach (var (group, escaped) in summary.GuardedEscapes)
        {
            if (guards.IsOpen(method, group)) Boundary(escaped);
            else Held(method, group).Escapes.Add(escaped);
        }
    }

    private Guarded Held(string method, int group)
    {
        if (!_held.TryGetValue((method, group), out var held)) _held.Add((method, group), held = new());
        return held;
    }

    // The groups the closure opened since the last settle, in the order it opened them: what the flow held of each joins it.
    private void ApplyOpenedGroups()
    {
        var opened = _view.Guards.Opened;
        for (; _openedTaken < opened.Count; _openedTaken++)
        {
            var (method, group) = opened[_openedTaken];
            if (!_held.Remove((method, group), out var held)) continue;
            foreach (var site in held.Sites) Register(site, method);
            foreach (var reached in held.Reached) Reach(reached);
            foreach (var escaped in held.Escapes) Boundary(escaped);
        }
    }

    private sealed class Guarded
    {
        internal List<FlowSite> Sites { get; } = [];

        internal List<MethodInstanceModel> Reached { get; } = [];

        internal List<MethodInstanceModel> Escapes { get; } = [];
    }

    // The bodies the closure analyzed since the last settle of methods the flow applied without one: each is applied
    // now, in name order, so its calls, allocations and returns join the flow.
    private void ApplyArrivedBodies()
    {
        if (_awaitingBodies.Count == 0) return;
        List<string>? arrived = null;
        foreach (var name in _awaitingBodies.Keys)
        {
            if (_view.MethodBodies.TryGetValue(name, out _)) (arrived ??= []).Add(name);
        }
        if (arrived is null) return;
        arrived.Sort(StringComparer.Ordinal);
        foreach (var name in arrived)
        {
            _queue.Enqueue(_awaitingBodies[name]);
            _awaitingBodies.Remove(name);
        }
    }

    // A list grown since the last settle (a closure resolves more targets as it goes): each new target serves the
    // calls whose receivers already include its type, and the calls that are top within its type.
    private void RefreshTargets()
    {
        foreach (var index in _indexes.Values)
        {
            var added = new List<DispatchTargetModel>();
            foreach (var list in index.Lists)
            {
                if (!_view.CurrentTargets.TryGetValue(list, out var targets) || targets.Count == index.Seen.GetValueOrDefault(list))
                    continue;
                index.Seen[list] = targets.Count;
                added.AddRange(index.Add(targets));
            }
            if (added.Count == 0) continue;
            if (index.Shared && !index.HubsMade)
            {
                foreach (var state in index.Sites) Share(index, state);
            }
            // Only the new targets: each serves the calls whose receivers include its type or whose bounds admit it (a
            // call dispatches only for a type that arrived or is within one of its bounds), in the order they joined.
            foreach (var target in added)
            {
                DispatchTargetModel[] one = [target];
                var number = index.Number(target.ReceiverType);
                foreach (var site in index.Calls.Sites(target.ReceiverType))
                    Dispatch(index.Sites[site], number, one, again: true);
            }
        }
    }

    // The call's arguments and result go through its list's hubs. Once per call, on a shared list: when the call
    // registers on one, or when its list first becomes shared (before any call shares its hubs).
    private void Share(TargetIndex index, SiteState state)
    {
        index.HubsMade = true;
        state.SharesHub = true;
        for (var argument = 0; argument < state.Site.ArgumentCount; argument++)
        {
            Graph.AddEdge(Graph.Id(new FlowNodeKey(FlowNodeKind.Argument, state.Site.Key, argument)),
                Graph.Id(new FlowNodeKey(FlowNodeKind.Argument, index.Hub, argument)), []);
            if (FlowReferents.ReferenceElement(DeclaredParameter(state.Site, argument)) is { } element)
                Exchange(state.Site.Key, index.Hub, argument, element);
        }
        if (state.Site.Result is { } result)
            Graph.AddEdge(Graph.Id(new FlowNodeKey(FlowNodeKind.Result, index.Hub)), Graph.Id(result), []);
    }

    // A dispatched call reaches a target for a receiver: the target's this is that receiver, its parameters take
    // the call's arguments, and its returns are the call's result.
    private void Dispatch(SiteState state, int number, IReadOnlyCollection<DispatchTargetModel> targets, bool again = false)
    {
        var index = state.Index!;
        if (!state.Dispatched.Add(number) && !again) return;
        var throughHubs = index.Shared && state.SharesHub;
        if (throughHubs && !again && state.Targets is null && !index.ServeThroughHubs(number, targets.Count)) return;
        var receiver = index.Receiver(number);
        Constructed(receiver);
        foreach (var target in targets)
        {
            var method = target.Method;
            state.Targets?.Add(method.CanonicalName);
            if (!method.Definition.IsStatic && !method.DeclaringType.IsValueType)
                Graph.AddObject(ReceiverParameter(method), new FlowObject.Exact(receiver));
            if (throughHubs)
            {
                if (index.ConnectedInstances.Add(method) && index.Connected.Add(method.CanonicalName))
                    ConnectHub(index, state.Site, method);
            }
            else if (_connected.Add((state.Site.Key, method.CanonicalName)))
            {
                Connect(state, method, method.FirstParameterArgument);
            }
        }
    }

    private void Invoke(SiteState state, MethodInstanceModel target)
    {
        state.Targets?.Add(target.CanonicalName);
        if (!_connected.Add((state.Site.Key, target.CanonicalName))) return;
        // An instance target or a closed static takes the delegate's bound object first.
        var shift = !target.Definition.IsStatic ||
            target.Signature.ParameterTypes.Length == state.Site.ArgumentCount + 1 ? 1 : 0;
        Connect(state, target, shift);
    }

    // A target of a shared list takes every call's arguments of that list and gives its returns to all of them.
    private void ConnectHub(TargetIndex index, FlowSite site, MethodInstanceModel target)
    {
        var shift = target.FirstParameterArgument;
        for (var argument = 0; argument < site.ArgumentCount; argument++)
        {
            if (ArgumentType(target, argument + shift) is { } type && IsReference(type))
            {
                Graph.AddEdge(Graph.Id(new FlowNodeKey(FlowNodeKind.Argument, index.Hub, argument)),
                    Parameter(target, argument + shift, type), []);
            }
            else if (FlowReferents.ReferenceElement(ArgumentType(target, argument + shift)) is { } element)
            {
                PassReferent(index.Hub, argument, target, argument + shift, element);
            }
        }
        if (IsReference(target.Signature.ReturnSignatureType))
        {
            Graph.AddEdge(Graph.Id(new FlowNodeKey(FlowNodeKind.Return, target.CanonicalName),
                target.Signature.ReturnSignatureType), Graph.Id(new FlowNodeKey(FlowNodeKind.Result, index.Hub)), []);
        }
        DispatchedReturnByReference(target);
        Reach(target);
    }

    private void Connect(SiteState state, MethodInstanceModel target, int shift)
    {
        for (var index = 0; index < state.Site.ArgumentCount; index++)
        {
            if (ArgumentType(target, index + shift) is { } type && IsReference(type))
            {
                Graph.AddEdge(Graph.Id(new FlowNodeKey(FlowNodeKind.Argument, state.Site.Key, index)),
                    Parameter(target, index + shift, type), []);
            }
            else if (FlowReferents.ReferenceElement(ArgumentType(target, index + shift)) is { } element)
            {
                PassReferent(state.Site.Key, index, target, index + shift, element);
            }
        }
        if (state.Site.Result is { } result)
        {
            Graph.AddEdge(Graph.Id(new FlowNodeKey(FlowNodeKind.Return, target.CanonicalName),
                target.Signature.ReturnSignatureType), Graph.Id(result), []);
        }
        DispatchedReturnByReference(target);
        Reach(target);
    }

    // An invoke whose receiver the analysis cannot follow may call any delegate of a compatible type, and, unless the
    // bound is followed, one made where the analysis does not see, whose result and stores it cannot follow.
    private void TopInvoke(SiteState state, FlowBound bound)
    {
        bound = bound.And(state.Site.Declaration.DeclaringType);
        state.TopCause ??= bound.Cause;
        var key = Key(bound);
        if (!state.TopBounds.Add(bound.Followed ? key + "|followed" : key)) return;
        if (!state.TopBounds.Contains(bound.Followed ? key : key + "|followed")) Join(state, key, bound);
        if (bound.Followed) return;
        for (var argument = 0; argument < state.Site.ArgumentCount; argument++)
        {
            if (FlowReferents.ReferenceElement(DeclaredParameter(state.Site, argument)) is not { } element) continue;
            Graph.AddTop(Referent(FlowNodeKey.ReferentWrite(ReferentVariable.SiteArgument, state.Site.Key, argument), element),
                FlowBound.Of(element, "invoke of a delegate the analysis does not follow stores through a by-reference argument"));
            Graph.AddEdge(Referent(FlowNodeKey.ReferentRead(ReferentVariable.SiteArgument, state.Site.Key, argument), element),
                Graph.Id(FlowNodeKey.Escape), []);
        }
        if (state.Site.Result is { } result)
        {
            var returned = state.Site.Declaration.Signature.ReturnSignatureType;
            Graph.AddTop(Graph.Id(result, returned), FlowBound.Of(returned, "invoke of a delegate the analysis does not follow"));
        }
    }

    // The site joins the group of invokes whose receivers the bound's types admit: it calls each delegate of them the
    // analysis knows, and each it learns of later (Created).
    private void Join(SiteState state, string key, FlowBound bound)
    {
        if (!_topInvokes.TryGetValue(key, out var group))
        {
            var family = Family(state.Site.Declaration.DeclaringType);
            group = new TopInvokeGroup(bound);
            foreach (var type in _delegateTypesByFamily.GetValueOrDefault(family) ?? [])
            {
                if (Graph.Within(type, bound)) group.Targets.AddRange(_delegateTargetsByType[type]);
            }
            _topInvokes.Add(key, group);
            if (!_topInvokesByFamily.TryGetValue(family, out var groups))
            {
                groups = [];
                _topInvokesByFamily.Add(family, groups);
            }
            groups.Add(group);
        }
        group.Sites.Add(state);
        for (var index = 0; index < group.Targets.Count; index++) Invoke(state, group.Targets[index]);
    }

    private void Created(FlowObject.Delegate created)
    {
        _delegateTargets.Add(created.Target.CanonicalName);
        if (!_delegateSet.Add(created)) return;
        _delegateObjects.Add(created);
        var family = Family(created.DelegateType);
        if (!_delegateTargetsByType.TryGetValue(created.DelegateType, out var ofType))
        {
            ofType = [];
            _delegateTargetsByType.Add(created.DelegateType, ofType);
            if (!_delegateTypesByFamily.TryGetValue(family, out var types))
            {
                types = [];
                _delegateTypesByFamily.Add(family, types);
            }
            types.Add(created.DelegateType);
        }
        ofType.Add(created.Target);
        foreach (var group in (_topInvokesByFamily.GetValueOrDefault(family) ?? []).ToArray())
        {
            if (!Graph.Within(created.DelegateType, group.Bound)) continue;
            group.Targets.Add(created.Target);
            for (var index = 0; index < group.Sites.Count; index++) Invoke(group.Sites[index], created.Target);
        }
        foreach (var bound in _escapedBounds.Values)
        {
            if (Graph.Within(created.DelegateType, bound)) Boundary(created.Target);
        }
    }

    private void Escaped(FlowObject? item, FlowBound? bound)
    {
        if (item is FlowObject.Delegate known) Boundary(known.Target);
        if (bound is null || !_escapedBounds.TryAdd(Key(bound), bound)) return;
        foreach (var (type, targets) in _delegateTargetsByType.ToArray())
        {
            if (!Graph.Within(type, bound)) continue;
            foreach (var target in targets.ToArray()) Boundary(target);
        }
    }

    private static string Family(CliTypeIdentity type) =>
        type is { Shape: CliTypeShape.GenericInstantiation, ElementType: { } definition }
            ? definition.CanonicalName
            : type.CanonicalName;

    private static string Key(FlowBound bound) => string.Join('|', bound.Types.Select(static type => type.CanonicalName));

    private sealed class TopInvokeGroup(FlowBound bound)
    {
        public FlowBound Bound { get; } = bound;
        public List<SiteState> Sites { get; } = [];
        public List<MethodInstanceModel> Targets { get; } = [];
    }

    private int Parameter(MethodInstanceModel method, int argument, CliTypeIdentity type) =>
        Graph.Id(new FlowNodeKey(FlowNodeKind.Parameter, method.CanonicalName, argument), type);

    // A dispatched target's receiver parameter, which each call that dispatches a receiver type to the target adds
    // that type to: found by the method's instance, by reference, without hashing its name into a node key. The first
    // lookup goes through Graph.Id, which makes the node and sets its declared type; for the same key and type it does
    // nothing again, and an instance equal to another but not the same one finds the same node there.
    private int ReceiverParameter(MethodInstanceModel method)
    {
        if (!_receiverParameters.TryGetValue(method, out var node))
            _receiverParameters.Add(method, node = Parameter(method, 0, method.DeclaringType));
        return node;
    }

    private int Referent(FlowNodeKey key, CliTypeIdentity element) => Graph.Id(key, element);

    // A call's (or a shared hub's) by-reference argument reaches a target's by-reference parameter: what the
    // argument's locations hold is what the parameter reads, and what the target stores through it reaches them.
    private void PassReferent(string owner, int argument, MethodInstanceModel target, int parameter, CliTypeIdentity element)
    {
        Graph.AddEdge(Referent(FlowNodeKey.ReferentRead(ReferentVariable.SiteArgument, owner, argument), element),
            Referent(FlowNodeKey.ReferentRead(ReferentVariable.Parameter, target.CanonicalName, parameter), element), []);
        Graph.AddEdge(Referent(FlowNodeKey.ReferentWrite(ReferentVariable.Parameter, target.CanonicalName, parameter), element),
            Referent(FlowNodeKey.ReferentWrite(ReferentVariable.SiteArgument, owner, argument), element), []);
    }

    // A call's by-reference argument goes through its shared list's hub: in to the hub's Read, back from its Write.
    private void Exchange(string site, string hub, int argument, CliTypeIdentity element)
    {
        Graph.AddEdge(Referent(FlowNodeKey.ReferentRead(ReferentVariable.SiteArgument, site, argument), element),
            Referent(FlowNodeKey.ReferentRead(ReferentVariable.SiteArgument, hub, argument), element), []);
        Graph.AddEdge(Referent(FlowNodeKey.ReferentWrite(ReferentVariable.SiteArgument, hub, argument), element),
            Referent(FlowNodeKey.ReferentWrite(ReferentVariable.SiteArgument, site, argument), element), []);
    }

    // A dispatched call's or invoke's result by reference is an address its caller does not follow: what the caller
    // stores through it may be anything of the element type, so the target's returned locations take a top.
    private void DispatchedReturnByReference(MethodInstanceModel target)
    {
        if (FlowReferents.ReferenceElement(target.Signature.ReturnSignatureType) is not { } element) return;
        Graph.AddTop(Referent(FlowNodeKey.ReferentWrite(ReferentVariable.Return, target.CanonicalName), element),
            FlowBound.Of(element, "returned by reference to a dispatched call"));
    }

    // The summarizer counts a site's arguments by its declaration's parameters, so each argument has one.
    private static CliTypeIdentity DeclaredParameter(FlowSite site, int argument) =>
        site.Declaration.Signature.ParameterSignatureTypes[argument];

    private sealed class Totals
    {
        private int _sites;
        private int _precise;
        private long _receiversToday;
        private long _receiversByFlow;
        private long _targetsToday;
        private long _targetsByFlow;

        internal void Add(bool precise, long receiversToday, long receiversByFlow, long targetsToday, long targetsByFlow)
        {
            _sites++;
            if (precise) _precise++;
            _receiversToday += receiversToday;
            _receiversByFlow += receiversByFlow;
            _targetsToday += targetsToday;
            _targetsByFlow += targetsByFlow;
        }

        internal ReceiverFlowSiteTotals Build() =>
            new(_sites, _precise, _receiversToday, _receiversByFlow, _targetsToday, _targetsByFlow);
    }

    // A method's IL arguments: an instance method's this first.
    private static int ArgumentCount(MethodInstanceModel method) => method.ArgumentCount;

    // Callers pass an argument of the method's own signature, or of a call with the same parameters (a delegate target
    // past its bound object); a struct method's this has no type (IReceiverFlowArgumentTypeReader).
    private CliTypeIdentity? ArgumentType(MethodInstanceModel method, int argument) =>
        _services.ArgumentTypes.Read(method, argument);

    private static bool IsReference(CliTypeIdentity type) => type.StackKind == CliValueKind.ManagedReference;
}
