// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.NullChecks;

// The linear values locals and arguments were last stored with, so a load of one is the value stored, in the slots
// that computed it: an inlined callee's argument, which the inliner stores to a local of its own, names the same address
// its caller computed. A value holds while neither its slot nor a slot it mentions is stored again, and only for a load
// of the kind it was stored as (a store to a local of another kind converts it). A bool, char or 1- or 2-byte local
// reads what was stored: ImplicitCoercionRewriter converts any value it cannot prove fits first, and a conversion has no
// linear value. Only loads of locals whose address is never taken read these. At most Capacity are kept, the oldest
// dropped first, so a store costs a bounded amount however long the code is; dropping one only loses a proof.
// Immutable, so a block hands its values to the blocks only it enters at no cost. The default is empty.
internal readonly struct StoredValues
{
    internal const int Capacity = 16;

    private readonly ImmutableArray<Entry> _entries;

    private StoredValues(ImmutableArray<Entry> entries) => _entries = entries;

    private readonly record struct Entry(Slot Slot, CliValueKind Kind, LinearValue Value);

    public static StoredValues Empty => default;

    private ImmutableArray<Entry> Entries => _entries.IsDefault ? [] : _entries;

    // The value the slot holds, loaded as the kind.
    public LinearValue? Of(Slot slot, CliValueKind kind)
    {
        foreach (var entry in Entries)
        {
            if (entry.Slot == slot) return entry.Kind == kind ? entry.Value : null;
        }
        return null;
    }

    // The values after a store of the value, of the kind, to the slot: those mentioning the slot move with it where the
    // store adds `shift` to its old value (i += k), and are gone otherwise; the slot holds the value, unless it mentions
    // the slot's old value.
    public StoredValues Stored(Slot slot, LinearValue? value, CliValueKind kind, Int128? shift)
    {
        var entries = ImmutableArray.CreateBuilder<Entry>(Entries.Length + 1);
        foreach (var entry in Entries)
        {
            if (entry.Slot == slot) continue;
            if (!entry.Value.Mentions(slot)) entries.Add(entry);
            else if (shift is { } by && entry.Value.Shifted(slot, by) is { } moved) entries.Add(entry with { Value = moved });
        }
        if (value is { } held && !held.Mentions(slot))
        {
            if (entries.Count == Capacity) entries.RemoveAt(0);
            entries.Add(new(slot, kind, held));
        }
        return new(entries.ToImmutable());
    }
}
