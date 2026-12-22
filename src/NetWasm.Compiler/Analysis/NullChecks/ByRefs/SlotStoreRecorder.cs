// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

internal sealed class SlotStoreRecorder(INonNullSlotRecorder nonNullSlots) : ISlotStoreRecorder
{
    private readonly INonNullSlotRecorder _nonNullSlots = nonNullSlots ?? throw new ArgumentNullException(nameof(nonNullSlots));

    public void Record((bool IsArgument, int Index) slot, CliValueKind kind, int block, ByRefBlockState state, ByRefMethodFacts facts, ByRefEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(evidence);
        var origins = state.Stack;
        var value = origins[^1];
        origins.RemoveAt(origins.Count - 1);
        var nonNull = value.Kind == AddressOriginKind.NonNull && !facts.Exposed.Contains(slot);
        // A stored value's linear value is in the slots' values at the store, so it does not go with it.
        state.Stored[slot] = nonNull ? value with { Value = null, Source = null, Data = null } : AddressOrigin.Unknown;
        state.Dereferenced.Remove(slot);
        if (nonNull)
        {
            evidence.NonNullStores[slot] = evidence.NonNullStores.GetValueOrDefault(slot) + 1;
            _nonNullSlots.Record(slot, block, evidence);
        }
        // The slot's new value as its old one plus a constant, where the store is of that (i += k).
        Int128? shift = value.Value is { } next && next.Terms == LinearValue.Of(slot).Terms ? next.Constant : null;
        state.Witnesses = shift is { } by ? state.Witnesses.Shifted(slot, by) : state.Witnesses.Without(slot);
        state.Values = state.Values.Stored(slot, value.Value, kind, shift);
        // A value loaded from the slot before the store still holds the old one.
        for (var index = 0; index < origins.Count; index++)
        {
            if (origins[index] is { Kind: AddressOriginKind.Loaded or AddressOriginKind.Stored } old && old.Slot == slot)
            {
                origins[index] = AddressOrigin.Unknown;
            }
            else if (origins[index].Value is { } earlier && earlier.Mentions(slot))
            {
                origins[index] = origins[index] with { Value = shift is { } moved ? earlier.Shifted(slot, moved) : null };
            }
        }
    }
}
