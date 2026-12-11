// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.NullChecks;

// The addresses accesses reached, as linear values of the slots that computed them, so a later address of the same terms
// is known non-null where its constant is from 0 to 64 KiB above a reached one's. An access through address a that did
// not throw NullReferenceException or trap read or wrote memory at a, so 1 <= a < M, the linear memory's maximum, and
// the memory plan keeps M at most 2^N - 64 KiB (on wasm32, 65,535 pages; any wasm64 memory is far below), so
// a + c, for 0 <= c <= 64 KiB, does not wrap to 0. Only upward: a - c can be 0.
//
// For each set of terms, the constants known non-null form one interval: each reached address covers 64 KiB from it,
// and covers overlapping or touching the interval join it; a cover apart from it replaces it, the newer access being
// the one later code is likelier to be near. At most Capacity sets of terms are kept, the oldest dropped first, so each
// access and store costs a bounded amount however long the code is; dropping one only loses a proof. Immutable, so a
// block hands its set to the blocks only it enters at no cost. The default is the empty set.
internal readonly struct AddressWitnesses
{
    public const int Reach = 65_536;

    internal const int Capacity = 16;

    private readonly ImmutableArray<Cover> _covers;

    private AddressWitnesses(ImmutableArray<Cover> covers) => _covers = covers;

    private readonly record struct Cover(LinearTerms Terms, Int128 Low, Int128 High);

    public static AddressWitnesses Empty => default;

    public bool IsEmpty => Covers.IsEmpty;

    private ImmutableArray<Cover> Covers => _covers.IsDefault ? [] : _covers;

    public bool Proves(LinearValue address) =>
        Find(address.Terms) is var index and >= 0 && Covers[index].Low <= address.Constant && address.Constant <= Covers[index].High;

    // The set after an access reached the address.
    public AddressWitnesses With(LinearValue reached)
    {
        var cover = new Cover(reached.Terms, reached.Constant, reached.Constant + Reach);
        var index = Find(reached.Terms);
        if (index < 0) return new((Covers.Length == Capacity ? Covers.RemoveAt(0) : Covers).Add(cover));
        var existing = Covers[index];
        if (cover.Low <= existing.High + 1 && existing.Low <= cover.High + 1)
        {
            cover = cover with { Low = Int128.Min(cover.Low, existing.Low), High = Int128.Max(cover.High, existing.High) };
        }
        return new(Covers.SetItem(index, cover));
    }

    // The set after a store set the slot to a value it does not follow: nothing mentioning the slot holds.
    public AddressWitnesses Without(Slot slot) => new(Covers.RemoveAll(cover => cover.Terms.Mentions(slot)));

    // The set after a store set the slot to its old value plus `shift`: the reached addresses are the same, each now
    // its constant less the slot's coefficient times the shift from the slot's new value.
    public AddressWitnesses Shifted(Slot slot, Int128 shift)
    {
        var covers = ImmutableArray.CreateBuilder<Cover>(Covers.Length);
        foreach (var cover in Covers)
        {
            var moved = cover.Terms.Coefficient(slot) * shift;
            if (!cover.Terms.Mentions(slot)) covers.Add(cover);
            else if (LinearValue.Fits(cover.Low - moved) && LinearValue.Fits(cover.High - moved))
            {
                covers.Add(cover with { Low = cover.Low - moved, High = cover.High - moved });
            }
        }
        return new(covers.ToImmutable());
    }

    // Where the cover of the terms is, or -1: there is at most one.
    private int Find(LinearTerms terms)
    {
        for (var index = 0; index < Covers.Length; index++)
        {
            if (Covers[index].Terms == terms) return index;
        }
        return -1;
    }
}
