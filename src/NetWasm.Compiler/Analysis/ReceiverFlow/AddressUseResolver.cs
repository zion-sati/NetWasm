// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// A view of a struct as data counts only where its address is used other than as one side of a typed move (a move
// between memory of one type, which moves nothing the flow does not already share) or a clear: an access through it,
// a move between other types, or a use the summarizer does not model. Memory accessed as another type, and the sides
// of a move between types, are re-typings the engine bridges with the data references location. Memory entered off
// its values' boundaries is accessed, passed and moved as bytes, whatever the type.
internal sealed class AddressUseResolver(IAddressMemoryFinder memories) : IAddressUseResolver
{
    private readonly IAddressMemoryFinder _memories = memories ?? throw new ArgumentNullException(nameof(memories));

    public AddressUseResolution Resolve(AddressUses uses)
    {
        ArgumentNullException.ThrowIfNull(uses);
        if (uses.Sites.Count == 0 && uses.Accesses.Count == 0 && uses.Moves.Count == 0 && uses.PointerViews.Count == 0 &&
            uses.Escapes.Count == 0)
        {
            return new([], []);
        }
        var addressed = _memories.Find(uses);
        var discharged = new DischargedNodes(uses);
        var retypings = new List<MemoryRetyping>();
        var seen = new HashSet<MemoryRetyping>();
        // Data read or written as data moves no reference.
        void Retyped(MemoryRetyping retyping)
        {
            if (AddressedTypes.IsData(retyping.Memory.Type) && (retyping.As is null || AddressedTypes.IsData(retyping.As))) return;
            if (seen.Add(retyping)) retypings.Add(retyping);
        }
        foreach (var address in uses.UsedAddresses) discharged.Add(address);
        foreach (var access in uses.Accesses)
        {
            discharged.Add(access.Address);
            foreach (var memory in addressed.Of(access.Address).Memories)
            {
                if (memory.Misaligned) Retyped(new(Aligned(memory), access.Type, access.Write, Block: true));
                else if (IsRetyped(memory, access.Type, access.ThroughData)) Retyped(new(memory, access.Type, access.Write));
            }
        }
        foreach (var (address, type) in uses.Escapes)
        {
            discharged.Add(address);
            foreach (var memory in addressed.Of(address).Memories)
            {
                if (type is not null && !memory.Misaligned && !IsRetyped(memory, type, throughData: false)) continue;
                foreach (var write in (ReadOnlySpan<bool>)[false, true])
                    Retyped(new(Aligned(memory), type, write, Block: type is null || memory.Misaligned));
            }
        }
        foreach (var move in uses.Moves)
        {
            var destination = addressed.Of(move.Destination);
            var source = addressed.Of(move.Source);
            if (IsTyped(destination, source)) continue;
            discharged.Add(move.Destination);
            discharged.Add(move.Source);
            foreach (var memory in source.Memories) Retyped(new(Aligned(memory), null, Write: false, Block: true));
            foreach (var memory in destination.Memories) Retyped(new(Aligned(memory), null, Write: true, Block: true));
        }
        var views = discharged.Sites().Select(site => uses.Sites[site].Viewed).OfType<CliTypeIdentity>().ToList();
        foreach (var (address, type) in uses.PointerViews)
        {
            var (memories, unknown) = addressed.Of(address);
            if (unknown || memories.Any(memory => memory.Misaligned || !memory.Type.Equals(type))) views.Add(type);
            views.AddRange(memories.Where(memory => !memory.Type.Equals(type) && AddressedTypes.IsStruct(memory.Type))
                .Select(static memory => memory.Type));
        }
        return new([.. views.Distinct()], [.. retypings]);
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

    // The nodes whose addresses are used, one body's: a use flows backward to the sites its address came through.
    private sealed class DischargedNodes(AddressUses uses)
    {
        private readonly bool[] _discharged = new bool[uses.NodeCount];
        private readonly Stack<int> _pending = new();

        internal void Add(ImmutableArray<AddressOrigin> origins)
        {
            Mark(origins);
            while (_pending.TryPop(out var node))
            {
                foreach (var stored in uses.Origins(node)) Mark(stored);
            }
        }

        internal IEnumerable<int> Sites() => Enumerable.Range(0, uses.Sites.Count).Where(site => _discharged[site]);

        private void Mark(ImmutableArray<AddressOrigin> origins)
        {
            foreach (var origin in origins)
            {
                if (uses.Node(origin) is not { } node || _discharged[node]) continue;
                _discharged[node] = true;
                _pending.Push(node);
            }
        }
    }
}
