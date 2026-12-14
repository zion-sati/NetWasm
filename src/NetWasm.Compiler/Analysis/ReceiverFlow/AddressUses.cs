// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// Where the addresses one method body computes point, and how the body uses them, resolved once the body is read
// (RECEIVER_TYPE_FLOW_DESIGN.md, 11.6). The summarizer reports what it meets: views of a struct as data, what is stored
// into the locals, parameters and join slots that hold addresses, and each use of an address. What a variable holds is
// known only at the end, since a loop's load comes before its store in block order.
//
// A view of a struct as data counts only where its address is used other than as one side of a typed move (a move
// between memory of one type, which moves nothing the flow does not already share) or a clear: an access through it,
// a move between other types, or a use the summarizer does not model. Memory accessed as another type, and the sides
// of a move between types, are re-typings the engine bridges with the data references location. Memory entered off
// its values' boundaries is accessed, passed and moved as bytes, whatever the type.
internal sealed class AddressUses
{
    // The memories one site or variable may point into before it counts as pointing anywhere: the bound keeps
    // resolution linear in the body's size.
    internal const int MaximumMemories = 16;

    private readonly List<Site> _sites = [];
    private readonly Dictionary<AddressVariable, int> _variables = [];
    private readonly List<List<ImmutableArray<AddressOrigin>>> _stores = [];
    private readonly List<ImmutableArray<AddressOrigin>> _used = [];
    private readonly List<Access> _accesses = [];
    private readonly List<Move> _moves = [];
    private readonly List<(ImmutableArray<AddressOrigin> Address, CliTypeIdentity Type)> _pointerViews = [];
    private readonly List<(ImmutableArray<AddressOrigin> Address, CliTypeIdentity? Type)> _escapes = [];

    // A view of a struct as data or back, at one call, from the address it was given.
    internal ImmutableArray<AddressOrigin> View(CliTypeIdentity viewed, ImmutableArray<AddressOrigin> argument)
    {
        _sites.Add(new(viewed, [argument]));
        return [new AddressOrigin.View(_sites.Count - 1)];
    }

    // An address a whole number of step values, or any number of bytes where step is null, away from the argument's:
    // memory of a type other than step is entered off the boundaries of its values.
    internal ImmutableArray<AddressOrigin> Offset(CliTypeIdentity? step, ImmutableArray<AddressOrigin> argument)
    {
        _sites.Add(new(null, [argument], Shifts: true, Step: step));
        return [new AddressOrigin.Offset(_sites.Count - 1)];
    }

    internal ImmutableArray<AddressOrigin> Load(AddressVariable variable) => [new AddressOrigin.Variable(Id(variable))];

    internal void Store(AddressVariable variable, ImmutableArray<AddressOrigin> value) => _stores[Id(variable)].Add(value);

    // A use the summarizer does not model.
    internal void Used(ImmutableArray<AddressOrigin> address)
    {
        if (!address.IsDefaultOrEmpty) _used.Add(address);
    }

    // A load or store of a type through the address. Through data, the value was taken from, or given to, the data
    // references location, whatever memory the address turns out to point into.
    internal void Accessed(ImmutableArray<AddressOrigin> address, CliTypeIdentity type, bool write, bool throughData = false)
    {
        if (!address.IsDefaultOrEmpty) _accesses.Add(new(address, type, write, throughData));
    }

    // An address that leaves the body for a place that reads and writes it as the type (a by-reference argument,
    // return or field), or as anything where the type is null (a pointer or a number stored, passed or returned).
    internal void Escaped(ImmutableArray<AddressOrigin> address, CliTypeIdentity? type)
    {
        if (!address.IsDefaultOrEmpty) _escapes.Add((address, type));
    }

    internal void Moved(ImmutableArray<AddressOrigin> destination, ImmutableArray<AddressOrigin> source) =>
        _moves.Add(new(destination, source));

    // A pointer used as an address of a struct (read or written through, or given a by-reference place of it): the
    // memory it points into is viewed as the struct, unless it is the struct's own or none (a null pointer).
    internal void ViewedAs(ImmutableArray<AddressOrigin> address, CliTypeIdentity type) => _pointerViews.Add((address, type));

    // The structs whose views count, and the re-typings.
    internal (ImmutableArray<CliTypeIdentity> Views, ImmutableArray<MemoryRetyping> Retypings) Resolve()
    {
        if (_sites.Count == 0 && _accesses.Count == 0 && _moves.Count == 0 && _pointerViews.Count == 0 && _escapes.Count == 0)
            return ([], []);
        var resolution = new Resolution(this);
        var retypings = new List<MemoryRetyping>();
        var seen = new HashSet<MemoryRetyping>();
        // Data read or written as data moves no reference.
        void Retyped(MemoryRetyping retyping)
        {
            if (AddressCalls.IsData(retyping.Memory.Type) && (retyping.As is null || AddressCalls.IsData(retyping.As))) return;
            if (seen.Add(retyping)) retypings.Add(retyping);
        }
        foreach (var address in _used) resolution.Discharge(address);
        foreach (var access in _accesses)
        {
            resolution.Discharge(access.Address);
            foreach (var memory in resolution.MemoriesOf(access.Address).Memories)
            {
                if (memory.Misaligned) Retyped(new(Aligned(memory), access.Type, access.Write, Block: true));
                else if (IsRetyped(memory, access.Type, access.ThroughData)) Retyped(new(memory, access.Type, access.Write));
            }
        }
        foreach (var (address, type) in _escapes)
        {
            resolution.Discharge(address);
            foreach (var memory in resolution.MemoriesOf(address).Memories)
            {
                if (type is not null && !memory.Misaligned && !IsRetyped(memory, type, throughData: false)) continue;
                foreach (var write in (ReadOnlySpan<bool>)[false, true])
                    Retyped(new(Aligned(memory), type, write, Block: type is null || memory.Misaligned));
            }
        }
        foreach (var move in _moves)
        {
            var destination = resolution.MemoriesOf(move.Destination);
            var source = resolution.MemoriesOf(move.Source);
            if (IsTyped(destination, source)) continue;
            resolution.Discharge(move.Destination);
            resolution.Discharge(move.Source);
            foreach (var memory in source.Memories) Retyped(new(Aligned(memory), null, Write: false, Block: true));
            foreach (var memory in destination.Memories) Retyped(new(Aligned(memory), null, Write: true, Block: true));
        }
        var views = resolution.DischargedSites().Select(site => _sites[site].Viewed).OfType<CliTypeIdentity>().ToList();
        foreach (var (address, type) in _pointerViews)
        {
            var (memories, unknown) = resolution.MemoriesOf(address);
            if (unknown || memories.Any(memory => memory.Misaligned || !memory.Type.Equals(type))) views.Add(type);
            views.AddRange(memories.Where(memory => !memory.Type.Equals(type) && AddressCalls.IsStruct(memory.Type))
                .Select(static memory => memory.Type));
        }
        return ([.. views.Distinct()], [.. retypings]);
    }

    // Memory accessed as its own type is no re-typing, nor is a location of references accessed as another reference
    // type, which the reference flow follows (and Unsafe.As's watch views). Through data it is one whatever the types:
    // the value went through the data references location instead of the memory.
    private static bool IsRetyped(AddressMemory memory, CliTypeIdentity type, bool throughData) =>
        throughData || !memory.Type.Equals(type) && !(IsReference(memory.Type) && IsReference(type));

    // A move between memory of one type, known on both sides and entered at its values' boundaries (a side that may be
    // null points into none).
    private static bool IsTyped((HashSet<AddressMemory> Memories, bool Unknown) destination,
        (HashSet<AddressMemory> Memories, bool Unknown) source) =>
        !destination.Unknown && !source.Unknown &&
        !destination.Memories.Concat(source.Memories).Any(static memory => memory.Misaligned) &&
        destination.Memories.Concat(source.Memories).Select(static memory => memory.Type).Distinct().Count() <= 1;

    // A re-typing names the memory, which the engine bridges the same wherever it was entered.
    private static AddressMemory Aligned(AddressMemory memory) => memory.Misaligned ? memory with { Misaligned = false } : memory;

    private static bool IsReference(CliTypeIdentity type) => type.StackKind == CliValueKind.ManagedReference;

    private int Id(AddressVariable variable)
    {
        if (!_variables.TryGetValue(variable, out var id))
        {
            id = _stores.Count;
            _variables.Add(variable, id);
            _stores.Add([]);
        }
        return id;
    }

    // A site's origins are its argument's, as a list like a variable's stores: a view's (Viewed is the struct), or an
    // offset's, which shifts them by whole Step values or, where Step is null, by bytes.
    private sealed record Site(CliTypeIdentity? Viewed, List<ImmutableArray<AddressOrigin>> Argument, bool Shifts = false,
        CliTypeIdentity? Step = null);

    private sealed record Access(ImmutableArray<AddressOrigin> Address, CliTypeIdentity Type, bool Write, bool ThroughData);

    private sealed record Move(ImmutableArray<AddressOrigin> Destination, ImmutableArray<AddressOrigin> Source);

    // The memories each site and variable may point into, and which sites are used: sites are nodes 0 to S - 1, the
    // variables follow. A node's memories flow forward to what reads it (a site's result, a variable's loads); a use
    // flows backward to the sites its address came through.
    private sealed class Resolution
    {
        private readonly AddressUses _uses;
        private readonly HashSet<AddressMemory>[] _memories;
        private readonly bool[] _unknown;
        private readonly bool[] _discharged;
        private readonly Stack<int> _pending = new();

        public Resolution(AddressUses uses)
        {
            _uses = uses;
            var count = uses._sites.Count + uses._stores.Count;
            _memories = new HashSet<AddressMemory>[count];
            _unknown = new bool[count];
            _discharged = new bool[count];
            var dependents = new List<int>[count];
            for (var node = 0; node < count; node++)
            {
                _memories[node] = [];
                dependents[node] = [];
            }
            for (var node = 0; node < count; node++)
            {
                // A variable nothing is stored into is read where the body does not say what it holds.
                if (Origins(node).Count == 0) _unknown[node] = true;
                foreach (var origins in Origins(node))
                {
                    // A store of an address the body does not name (a pointer loaded from memory, a number).
                    if (origins.IsDefaultOrEmpty) _unknown[node] = true;
                    foreach (var origin in origins)
                    {
                        if (origin is AddressOrigin.Memory { Value: var memory }) Add(node, memory);
                        else if (Node(origin) is { } from) dependents[from].Add(node);
                    }
                }
            }
            var queue = new Queue<int>(Enumerable.Range(0, count));
            var queued = Enumerable.Repeat(true, count).ToArray();
            while (queue.TryDequeue(out var node))
            {
                queued[node] = false;
                foreach (var dependent in dependents[node])
                {
                    if (Merge(dependent, node) && !queued[dependent])
                    {
                        queued[dependent] = true;
                        queue.Enqueue(dependent);
                    }
                }
            }
        }

        // The memories an address may point into, and whether it may point into memory the body does not name.
        internal (HashSet<AddressMemory> Memories, bool Unknown) MemoriesOf(ImmutableArray<AddressOrigin> origins)
        {
            var memories = new HashSet<AddressMemory>();
            var unknown = false;
            foreach (var origin in origins)
            {
                if (origin is AddressOrigin.Memory { Value: var memory }) memories.Add(memory);
                if (Node(origin) is not { } node) continue;
                memories.UnionWith(_memories[node]);
                unknown |= _unknown[node];
            }
            return (memories, unknown || origins.IsDefaultOrEmpty);
        }

        internal void Discharge(ImmutableArray<AddressOrigin> origins)
        {
            Mark(origins);
            while (_pending.TryPop(out var node))
            {
                foreach (var stored in Origins(node)) Mark(stored);
            }
        }

        internal IEnumerable<int> DischargedSites() =>
            Enumerable.Range(0, _uses._sites.Count).Where(site => _discharged[site]);

        private void Mark(ImmutableArray<AddressOrigin> origins)
        {
            foreach (var origin in origins)
            {
                if (Node(origin) is not { } node || _discharged[node]) continue;
                _discharged[node] = true;
                _pending.Push(node);
            }
        }

        private List<ImmutableArray<AddressOrigin>> Origins(int node) =>
            node < _uses._sites.Count ? _uses._sites[node].Argument : _uses._stores[node - _uses._sites.Count];

        // A site's or variable's node; memory and constants have none.
        private int? Node(AddressOrigin origin) => origin switch
        {
            AddressOrigin.View view => view.Site,
            AddressOrigin.Offset offset => offset.Site,
            AddressOrigin.Variable variable => _uses._sites.Count + variable.Index,
            _ => null,
        };

        private bool Merge(int node, int from)
        {
            var changed = !_unknown[node] && _unknown[from];
            _unknown[node] |= _unknown[from];
            foreach (var memory in _memories[from]) changed |= Add(node, memory);
            return changed;
        }

        private bool Add(int node, AddressMemory memory)
        {
            if (node < _uses._sites.Count && _uses._sites[node] is { Shifts: true } site && !memory.Type.Equals(site.Step))
                memory = memory with { Misaligned = true };
            if (_memories[node].Count < MaximumMemories) return _memories[node].Add(memory);
            if (_memories[node].Contains(memory) || _unknown[node]) return false;
            _unknown[node] = true;
            return true;
        }
    }
}
