// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Controlled node splitting (J. Janssen and H. Corporaal, "Making graphs reducible with controlled node splitting",
// TOPLAS 1997). The cycles are found as a loop nesting forest (B. Steensgaard): the strongly connected components of the
// reachable blocks, then those of each component without the one block it is entered at, and so on inwards. A component
// entered at one block is a loop with that block as its header. A component entered at several is split: one entry, the
// header, stays; for each other entry, the blocks of the component reached from it without passing the header are copied
// once, the copies branch to copies, to the header or out of the component as their origins do, and the branches from
// outside the component into that entry go to its copy instead. The component is then entered at its header alone. The
// header is the entry whose split copies the fewest instructions, of equals the lowest numbered. (A component that holds
// the graph's entry is entered there alone: whatever branches into it is reached from that entry, so is in it too.)
// After a split the forest is found again, since copies change the graph. Finding it visits each node once for each
// component it nests in, so the forest's depth and the number of splits are capped: the work stays linear in the graph.
internal sealed class IrreducibleCycleSplitter : IIrreducibleCycleSplitter
{
    // The instructions all copies of a graph may hold: the blocks a C# iterator's resumption or a goto into a loop leaves
    // between two entries (an increment, a test) fit, and a large cycle keeps its dispatcher rather than double its code.
    internal const int MaxCopiedInstructions = 64;

    // A component entered at more blocks than this keeps its dispatcher: choosing its header walks it once for each pair
    // of entries.
    internal const int MaxEntries = 8;

    // Splits of one graph. Each copies at least one block, so the instruction budget bounds them as well; this bounds the
    // rounds of analysis when the copied blocks are tiny.
    internal const int MaxSplits = 16;

    // Components nested in components: a graph with deeper cycles keeps its dispatcher.
    internal const int MaxDepth = 32;

    public IrreducibleCycleSplit? Split(IrreducibleCycleSplitRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Instructions.Length != request.Successors.Length ||
            request.EntersWithValues.Length != request.Successors.Length ||
            (uint)request.Entry >= (uint)request.Successors.Length)
        {
            throw new ArgumentException("A split request needs an instruction count and a stack state for each block, and " +
                "an entry among them.", nameof(request));
        }
        var graph = new Graph(request);
        var copied = 0;
        for (var splits = 0; ; splits++)
        {
            var (component, tooDeep) = graph.FindComponentWithEntries();
            if (tooDeep)
            {
                return null;
            }
            if (component is null)
            {
                return graph.Result();
            }
            if (splits == MaxSplits || component.Entries.Count > MaxEntries ||
                graph.Plan(component) is not { } plan || copied + plan.Instructions > MaxCopiedInstructions)
            {
                return null;
            }
            copied += plan.Instructions;
            graph.Apply(component, plan);
        }
    }

    private sealed record Component(int[] Nodes, List<int> Entries, int Stamp, List<int>[] Predecessors);

    private sealed record SplitPlan(int Header, List<(int Entry, List<int> Nodes)> Copies, int Instructions);

    private sealed class Graph
    {
        private readonly IrreducibleCycleSplitRequest _request;
        private readonly List<int> _origins;
        private readonly List<int[]> _successors;
        private int[] _components = [];
        private int _componentStamp;
        private int[] _index = [];
        private int[] _low = [];
        private bool[] _onStack = [];

        internal Graph(IrreducibleCycleSplitRequest request)
        {
            _request = request;
            _origins = [.. Enumerable.Range(0, request.Successors.Length)];
            _successors = [.. request.Successors.Select(successors => successors.ToArray())];
        }

        internal IrreducibleCycleSplit Result() =>
            new([.. _origins], [.. _successors.Select(successors => ImmutableArray.Create(successors))]);

        // The first component of the loop nesting forest entered at more than one node, with the nodes it is entered
        // at in ascending order: the graph's entry, if the component holds it, and each node with a reachable
        // predecessor outside it. TooDeep when the forest nests deeper than MaxDepth.
        internal (Component? Component, bool TooDeep) FindComponentWithEntries()
        {
            var count = _successors.Count;
            var reachable = Reach(_request.Entry);
            var predecessors = new List<int>[count];
            for (var node = 0; node < count; node++)
            {
                predecessors[node] = [];
            }
            foreach (var node in reachable)
            {
                foreach (var successor in _successors[node])
                {
                    predecessors[successor].Add(node);
                }
            }
            _components = new int[count];
            _componentStamp = 0;
            _index = new int[count];
            _low = new int[count];
            _onStack = new bool[count];
            var sets = new Stack<(int[] Nodes, int Depth)>();
            sets.Push((reachable, 0));
            var inSet = new int[count];
            var setStamp = 0;
            while (sets.TryPop(out var item))
            {
                var (set, depth) = item;
                if (depth > MaxDepth)
                {
                    return (null, true);
                }
                setStamp++;
                foreach (var node in set)
                {
                    inSet[node] = setStamp;
                }
                foreach (var nodes in StronglyConnected(set, inSet, setStamp))
                {
                    if (nodes.Length == 1 && !_successors[nodes[0]].Contains(nodes[0]))
                    {
                        continue;
                    }
                    var stamp = ++_componentStamp;
                    foreach (var node in nodes)
                    {
                        _components[node] = stamp;
                    }
                    var entries = nodes
                        .Where(node => node == _request.Entry ||
                            predecessors[node].Exists(predecessor => _components[predecessor] != stamp))
                        .Order()
                        .ToList();
                    if (entries.Count > 1)
                    {
                        return (new Component(nodes, entries, stamp, predecessors), false);
                    }
                    sets.Push(([.. nodes.Where(node => node != entries[0])], depth + 1));
                }
            }
            return (null, false);
        }

        // The header that copies the fewest instructions, with the nodes copied for each other entry; null when every
        // choice copies a node entered with values on the stack.
        internal SplitPlan? Plan(Component component)
        {
            SplitPlan? best = null;
            foreach (var header in component.Entries)
            {
                var copies = new List<(int Entry, List<int> Nodes)>();
                var instructions = 0;
                var copiesValues = false;
                foreach (var entry in component.Entries.Where(entry => entry != header))
                {
                    var nodes = ReachWithin(entry, header, component.Stamp);
                    foreach (var node in nodes)
                    {
                        copiesValues |= _request.EntersWithValues[_origins[node]];
                        instructions += _request.Instructions[_origins[node]];
                    }
                    copies.Add((entry, nodes));
                }
                if (!copiesValues && (best is null || instructions < best.Instructions))
                {
                    best = new(header, copies, instructions);
                }
            }
            return best;
        }

        internal void Apply(Component component, SplitPlan plan)
        {
            foreach (var (entry, nodes) in plan.Copies)
            {
                var copies = new Dictionary<int, int>(nodes.Count);
                foreach (var node in nodes)
                {
                    copies.Add(node, _origins.Count);
                    _origins.Add(_origins[node]);
                    _successors.Add([]);
                }
                foreach (var node in nodes)
                {
                    _successors[copies[node]] = [.. _successors[node]
                        .Select(successor => copies.TryGetValue(successor, out var copy) ? copy : successor)];
                }
                // Branches from outside the component into the entry go to its copy, in their places among the
                // predecessor's successors. Copies made for other entries branch only to copies, the header or out
                // of the component, so the predecessors found before the split are all there are.
                foreach (var predecessor in component.Predecessors[entry].Distinct())
                {
                    if (_components[predecessor] == component.Stamp)
                    {
                        continue;
                    }
                    var successors = _successors[predecessor];
                    for (var index = 0; index < successors.Length; index++)
                    {
                        if (successors[index] == entry)
                        {
                            successors[index] = copies[entry];
                        }
                    }
                }
            }
        }

        private int[] Reach(int start)
        {
            var reached = new bool[_successors.Count];
            var order = new List<int> { start };
            reached[start] = true;
            for (var index = 0; index < order.Count; index++)
            {
                foreach (var successor in _successors[order[index]])
                {
                    if (!reached[successor])
                    {
                        reached[successor] = true;
                        order.Add(successor);
                    }
                }
            }
            return [.. order];
        }

        // The component's nodes reached from start without passing avoid.
        private List<int> ReachWithin(int start, int avoid, int stamp)
        {
            var reached = new HashSet<int> { start };
            var order = new List<int> { start };
            for (var index = 0; index < order.Count; index++)
            {
                foreach (var successor in _successors[order[index]])
                {
                    if (successor != avoid && _components[successor] == stamp && reached.Add(successor))
                    {
                        order.Add(successor);
                    }
                }
            }
            return order;
        }

        // Tarjan's strongly connected components of the set's nodes and the edges between them, with an explicit stack.
        // Its arrays are the round's, reset for the set's nodes only, so a set costs its own size.
        private List<int[]> StronglyConnected(int[] set, int[] inSet, int setStamp)
        {
            var index = _index;
            var low = _low;
            var onStack = _onStack;
            foreach (var node in set)
            {
                index[node] = -1;
            }
            var components = new List<int[]>();
            var pending = new Stack<int>();
            var frames = new Stack<(int Node, int Next)>();
            var counter = 0;
            foreach (var root in set)
            {
                if (index[root] != -1)
                {
                    continue;
                }
                Visit(root);
                while (frames.TryPop(out var frame))
                {
                    var (node, next) = frame;
                    var successors = _successors[node];
                    var descended = false;
                    while (next < successors.Length)
                    {
                        var successor = successors[next++];
                        if (inSet[successor] != setStamp)
                        {
                            continue;
                        }
                        if (index[successor] == -1)
                        {
                            frames.Push((node, next));
                            Visit(successor);
                            descended = true;
                            break;
                        }
                        if (onStack[successor])
                        {
                            low[node] = Math.Min(low[node], index[successor]);
                        }
                    }
                    if (descended)
                    {
                        continue;
                    }
                    if (low[node] == index[node])
                    {
                        var nodes = new List<int>();
                        int member;
                        do
                        {
                            member = pending.Pop();
                            onStack[member] = false;
                            nodes.Add(member);
                        }
                        while (member != node);
                        components.Add([.. nodes]);
                    }
                    if (frames.TryPeek(out var parent))
                    {
                        low[parent.Node] = Math.Min(low[parent.Node], low[node]);
                    }
                }
            }
            return components;

            void Visit(int node)
            {
                index[node] = low[node] = counter++;
                pending.Push(node);
                onStack[node] = true;
                frames.Push((node, 0));
            }
        }
    }
}
