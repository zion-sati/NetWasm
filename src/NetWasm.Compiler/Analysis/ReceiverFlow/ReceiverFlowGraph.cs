// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// A node's value as the graph holds it: the objects that reach it, and the bounds of what it cannot follow.
internal sealed record FlowValue(ImmutableArray<FlowObject> Objects, ImmutableArray<FlowBound> Tops)
{
    public bool IsPrecise => Tops.IsEmpty;
}

// The receiver flow graph (RECEIVER_TYPE_FLOW_DESIGN.md, 4.5): nodes hold sets of objects and top bounds, edges carry
// them through casts, and only what a node newly gains travels on. Sets only grow and are capped, so propagation
// ends; each value crosses each edge once.
internal sealed class ReceiverFlowGraph(
    ITypeRelationshipClassifier relationships,
    ITypeRelationshipKeyResolver relationshipKeys,
    TypePairMemo passes,
    IRetypedReferenceClassifier retypedReferences)
{
    // More objects than this make a node top, bounded by its declared type.
    internal const int MaximumObjects = 64;

    // More bounds than this are kept as one, of the types all of them require. The bound then depends on the order they
    // came in, so past it an edit's module may differ from a clean build's: both are right, and one may be larger.
    internal const int MaximumBounds = 64;

    private readonly ITypeRelationshipClassifier _relationships =
        relationships ?? throw new ArgumentNullException(nameof(relationships));
    private readonly ITypeRelationshipKeyResolver _relationshipKeys =
        relationshipKeys ?? throw new ArgumentNullException(nameof(relationshipKeys));
    private readonly Dictionary<FlowNodeKey, int> _ids = [];
    private readonly List<Node> _nodes = [];
    private readonly Dictionary<FlowObject, int> _objectIds = [];
    private readonly List<FlowObject> _objects = [];
    private readonly Queue<int> _pending = new();
    // Whether an object of one type passes a cast to another (Passes), one byte a pair in rows by the target type, with
    // the numbers of the compile's classifier: as one dictionary keyed by both identities, its lookups missed the cache
    // and took 17 of the 40 s Within spent on the issue-253 three-app at O0. Graphs over the same type relationships
    // may share it (ReceiverFlowServices.Passes).
    private readonly TypePairMemo _passes = passes ?? throw new ArgumentNullException(nameof(passes));
    private readonly IRetypedReferenceClassifier _retypedReferences =
        retypedReferences ?? throw new ArgumentNullException(nameof(retypedReferences));
    private int _edgeCount;

    public int NodeCount => _nodes.Count;

    public int EdgeCount => _edgeCount;

    // Most nodes hold few values and have few edges: each list is made when first needed, and a node's objects are
    // searched in order until there are enough of them for a set.
    private sealed class Node(FlowNodeKey key)
    {
        private const int SetThreshold = 16;
        private HashSet<int>? _set;
        private HashSet<(int To, ImmutableArray<CliTypeIdentity> Casts)>? _edges;

        public FlowNodeKey Key { get; } = key;
        public CliTypeIdentity? Declared { get; set; }
        public List<int>? Objects { get; private set; }
        public List<FlowBound>? Tops { get; set; }
        public List<(int To, ImmutableArray<CliTypeIdentity> Casts)>? Out { get; set; }
        public List<Action<FlowObject?, FlowBound?>>? Watchers { get; set; }
        public int DeliveredObjects { get; set; }
        public int DeliveredTops { get; set; }
        public bool Queued { get; set; }
        public bool Capped { get; set; }
        // Past the cap, whether the node stopped listing an object that is not a delegate with a known target.
        public bool Unlisted { get; set; }
        public int ObjectCount => Objects?.Count ?? 0;
        public int TopCount => Tops?.Count ?? 0;
        public int OutCount => Out?.Count ?? 0;
        public int WatcherCount => Watchers?.Count ?? 0;

        // Only a capped node is asked, and a node keeps its objects in a set from SetThreshold on, long before the cap.
        internal bool Lists(int id) => _set!.Contains(id);

        // Adds an edge the node does not have yet: a target and casts, compared type by type. A node's edges are searched
        // in order until there are enough of them for a set; one set of every edge in the graph missed the cache on
        // nearly every edge it added (15 of the 60 s the issue-253 three-app's receiver flow took at O0).
        internal bool AddEdge(int to, ImmutableArray<CliTypeIdentity> casts)
        {
            Out ??= new List<(int To, ImmutableArray<CliTypeIdentity> Casts)>(4);
            if (_edges is not null)
            {
                if (!_edges.Add((to, casts))) return false;
            }
            else
            {
                foreach (var edge in Out)
                {
                    if (edge.To == to && SameCasts(edge.Casts, casts)) return false;
                }
            }
            Out.Add((to, casts));
            if (_edges is null && Out.Count == SetThreshold) _edges = new(Out, EdgeComparer.Instance);
            return true;
        }

        internal bool AddObject(int id)
        {
            Objects ??= new List<int>(4);
            if (_set is not null ? !_set.Add(id) : Objects.Contains(id)) return false;
            Objects.Add(id);
            if (_set is null && Objects.Count == SetThreshold) _set = [.. Objects];
            return true;
        }
    }

    internal int Id(FlowNodeKey key, CliTypeIdentity? declared = null)
    {
        if (!_ids.TryGetValue(key, out var id))
        {
            id = _nodes.Count;
            _ids.Add(key, id);
            _nodes.Add(new Node(key));
        }
        var node = _nodes[id];
        // The data references location holds what views of many types store, so no one of them bounds it: a cap's top
        // there is unbounded.
        if (node.Declared is null && declared is not null && !declared.ContainsGenericParameters &&
            key.Kind != FlowNodeKind.DataReferences)
        {
            node.Declared = declared;
        }
        return id;
    }

    internal void Apply(FlowEdge edge)
    {
        ArgumentNullException.ThrowIfNull(edge);
        var target = Id(edge.Target, edge.TargetType);
        switch (edge.Source)
        {
            case FlowSource.Object { Value: var value }:
                AddObject(target, value);
                break;
            case FlowSource.Top { Bound: var bound }:
                AddTop(target, bound);
                break;
            case FlowSource.Node { Key: var key, Casts: var casts }:
                AddEdge(Id(key), target, casts);
                break;
        }
    }

    internal void AddEdge(int from, int to, ImmutableArray<CliTypeIdentity> casts)
    {
        casts = casts.IsDefault ? [] : casts;
        if (from == to && casts.IsEmpty) return;
        var source = _nodes[from];
        if (!source.AddEdge(to, casts)) return;
        _edgeCount++;
        // What the source already holds crosses the new edge now; later gains cross with the rest.
        for (var index = 0; index < source.DeliveredObjects; index++) Send(source.Objects![index], to, casts);
        for (var index = 0; index < source.DeliveredTops; index++) SendTop(source.Tops![index], to, casts);
    }

    internal void AddObject(int node, FlowObject value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (!_objectIds.TryGetValue(value, out var id))
        {
            id = _objects.Count;
            _objectIds.Add(value, id);
            _objects.Add(value);
        }
        AddObjectId(node, id);
    }

    // A node keeps only bounds none of its others admits all of: a bound another one includes adds no receiver, and
    // kept, it would count toward the cap (a field of type object that a string reaches through casts to eight
    // unrelated types holds [string] alone, not nine conjunctions that each admit a part of it).
    internal void AddTop(int node, FlowBound bound)
    {
        var target = _nodes[node];
        var tops = target.Tops ??= [];
        bound = Tested(bound);
        foreach (var existing in tops)
        {
            if (Includes(existing, bound)) return;
        }
        if (tops.Count >= MaximumBounds && !tops.Any(existing => Includes(bound, existing)))
        {
            // Past the cap the node keeps one bound that admits everything each of its bounds admits: the types every
            // one of them requires (a value assignable to all of one bound's types is assignable to the types they
            // share). It includes each of them, which go.
            bound = new FlowBound([.. bound.Types.Where(type => tops.All(existing => existing.Types.Contains(type)))],
                $"more than {MaximumBounds} bounds")
            {
                Followed = bound.Followed && tops.All(static existing => existing.Followed),
            };
        }
        // What the new bound includes goes. Its successors keep what it already sent them, and the new bound, which
        // admits all of it, reaches every edge and watcher the node has or gains.
        for (var index = tops.Count - 1; index >= 0; index--)
        {
            if (!Includes(bound, tops[index])) continue;
            tops.RemoveAt(index);
            if (index < target.DeliveredTops) target.DeliveredTops--;
        }
        tops.Add(bound);
        Enqueue(target, node);
    }

    // What a value passed a cast to last, it is. A type before it may be a declared one the object is none of, so where a
    // reference of that type may hold such an object, it excludes none.
    private FlowBound Tested(FlowBound bound) =>
        bound.Types.Length < 2 || !bound.Types[..^1].Any(_retypedReferences.MayHoldAnother) ? bound
            : bound with { Types = [.. bound.Types[..^1].Where(type => !_retypedReferences.MayHoldAnother(type)), bound.Types[^1]] };

    // Whether the first bound admits everything the second does: each type it requires, the second requires too, and
    // a followed bound includes only followed ones.
    private static bool Includes(FlowBound wider, FlowBound narrower)
    {
        if (wider.Followed && !narrower.Followed) return false;
        foreach (var type in wider.Types)
        {
            if (!narrower.Types.Contains(type)) return false;
        }
        return true;
    }

    // Calls back with every object and bound the node holds and gains, during propagation.
    internal void Watch(int node, Action<FlowObject?, FlowBound?> watcher)
    {
        ArgumentNullException.ThrowIfNull(watcher);
        var target = _nodes[node];
        (target.Watchers ??= []).Add(watcher);
        for (var index = 0; index < target.DeliveredObjects; index++) watcher(_objects[target.Objects![index]], null);
        for (var index = 0; index < target.DeliveredTops; index++) watcher(null, target.Tops![index]);
    }

    internal void Propagate()
    {
        while (_pending.TryDequeue(out var id))
        {
            var node = _nodes[id];
            node.Queued = false;
            while (node.DeliveredObjects < node.ObjectCount || node.DeliveredTops < node.TopCount)
            {
                // Edges and watchers added while a value is delivered have it already (AddEdge, Watch); going on to
                // them again only finds it there.
                if (node.DeliveredObjects < node.ObjectCount)
                {
                    var value = node.Objects![node.DeliveredObjects++];
                    for (var index = 0; index < node.OutCount; index++) Send(value, node.Out![index].To, node.Out[index].Casts);
                    for (var index = 0; index < node.WatcherCount; index++) node.Watchers![index](_objects[value], null);
                }
                else
                {
                    var bound = node.Tops![node.DeliveredTops++];
                    for (var index = 0; index < node.OutCount; index++) SendTop(bound, node.Out![index].To, node.Out[index].Casts);
                    for (var index = 0; index < node.WatcherCount; index++) node.Watchers![index](null, bound);
                }
            }
        }
    }

    public bool HasPending => _pending.Count > 0;

    internal FlowValue Value(FlowNodeKey key)
    {
        if (!_ids.TryGetValue(key, out var id)) return new FlowValue([], []);
        var node = _nodes[id];
        return new FlowValue([.. (node.Objects ?? []).Select(index => _objects[index])], [.. node.Tops ?? []]);
    }

    // Whether an object of the type can pass a cast to the target: it can unless they are unrelated. The first answer for
    // a pair is the memo's.
    internal bool Passes(CliTypeIdentity type, CliTypeIdentity target)
    {
        if (type.Equals(target)) return true;
        if (_passes.TryGet(type, target, out var known)) return known != 0;
        var passes = MayReach(type, target) && MayRelateArguments(type, target) &&
            _relationships.Classify(type, target).Characteristics is not TypeRelationshipCharacteristics.None;
        _passes.Add(type, target, passes ? (byte)1 : (byte)0);
        return passes;
    }

    // A target whose key is not among the type's keys is never assignable from it (TypeRelationshipKeys), so the pair is
    // not classified: on the issue-253 three-app at O0, classifying pairs no cast had asked before was a quarter of the
    // first closure's receiver flow, most of them unrelated.
    private bool MayReach(CliTypeIdentity type, CliTypeIdentity target)
    {
        var keys = _relationshipKeys.Resolve(type);
        if (keys.Unbounded) return true;
        var targetKeys = _relationshipKeys.Resolve(target);
        return targetKeys.Unbounded || keys.Reachable.Contains(targetKeys.Own);
    }

    private static bool SameCasts(ImmutableArray<CliTypeIdentity> first, ImmutableArray<CliTypeIdentity> second)
    {
        if (first.Length != second.Length) return false;
        for (var index = 0; index < first.Length; index++)
        {
            if (!first[index].Equals(second[index])) return false;
        }
        return true;
    }

    // Edges equal when their targets are and their casts are the same types in the same order.
    internal sealed class EdgeComparer : IEqualityComparer<(int To, ImmutableArray<CliTypeIdentity> Casts)>
    {
        public static EdgeComparer Instance { get; } = new();

        public bool Equals((int To, ImmutableArray<CliTypeIdentity> Casts) x, (int To, ImmutableArray<CliTypeIdentity> Casts) y) =>
            x.To == y.To && SameCasts(x.Casts, y.Casts);

        public int GetHashCode((int To, ImmutableArray<CliTypeIdentity> Casts) edge)
        {
            var hash = new HashCode();
            hash.Add(edge.To);
            foreach (var cast in edge.Casts) hash.Add(cast);
            return hash.ToHashCode();
        }
    }

    // Two instantiations of one generic definition are related only where each pair of arguments is the same type or
    // two reference types related one way or the other (variance): a cheap test that answers most of the questions an
    // invoke's or a cast's family of instantiations asks, before the classifier.
    private bool MayRelateArguments(CliTypeIdentity type, CliTypeIdentity target)
    {
        if (type is not { Shape: CliTypeShape.GenericInstantiation, ElementType: { } definition } ||
            target is not { Shape: CliTypeShape.GenericInstantiation } || !definition.Equals(target.ElementType) ||
            type.TypeArguments.Length != target.TypeArguments.Length)
        {
            return true;
        }
        for (var index = 0; index < type.TypeArguments.Length; index++)
        {
            var (argument, other) = (type.TypeArguments[index], target.TypeArguments[index]);
            if (argument.Equals(other)) continue;
            if (argument.IsValueType || other.IsValueType) return false;
            if (!Passes(argument, other) && !Passes(other, argument)) return false;
        }
        return true;
    }

    // Whether a type is within a bound: assignable to every type of its conjunction.
    internal bool Within(CliTypeIdentity type, FlowBound bound)
    {
        foreach (var target in bound.Types)
        {
            if (!Passes(type, target)) return false;
        }
        return true;
    }

    private void Send(int value, int to, ImmutableArray<CliTypeIdentity> casts)
    {
        var type = _objects[value].Type;
        foreach (var cast in casts)
        {
            if (!Passes(type, cast)) return;
        }
        AddObjectId(to, value);
    }

    private void AddObjectId(int node, int id)
    {
        var target = _nodes[node];
        if (target.Capped)
        {
            // Past the cap the node lists nothing more: its bound stands for what it no longer lists. While that is only
            // delegates the analysis saw made, the bound is followed; the first other object (a delegate made where the
            // analysis does not see its target) gives the node a bound like any other.
            if (!target.Unlisted && _objects[id] is not FlowObject.Delegate && !target.Lists(id))
            {
                target.Unlisted = true;
                AddTop(node, FlowBound.Of(target.Declared, $"more than {MaximumObjects} types"));
            }
            return;
        }
        if (!target.AddObject(id)) return;
        if (target.ObjectCount > MaximumObjects)
        {
            target.Capped = true;
            AddTop(node, FlowBound.Of(target.Declared, $"more than {MaximumObjects} types") with { Followed = true });
        }
        Enqueue(target, node);
    }

    private void SendTop(FlowBound bound, int to, ImmutableArray<CliTypeIdentity> casts)
    {
        foreach (var cast in casts) bound = bound.And(cast);
        AddTop(to, bound);
    }

    private void Enqueue(Node node, int id)
    {
        if (node.Queued) return;
        node.Queued = true;
        _pending.Enqueue(id);
    }
}
