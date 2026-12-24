// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

// A slot whose address is never taken holds what the block last stored to it; a non-null address where the block
// dereferenced it, or no caller passes null and the method never stores it; else what it held when the block began.
internal sealed class SlotLoadReader : ISlotLoadReader
{
    public AddressOrigin Read((bool IsArgument, int Index) slot, CliValueKind? pushed, ByRefBlockState state, ByRefMethodFacts facts)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(facts);
        if (facts.Exposed.Contains(slot)) return AddressOrigin.Unknown;
        var origin = state.Stored.TryGetValue(slot, out var held)
            ? held.Kind == AddressOriginKind.NonNull ? held : new AddressOrigin(AddressOriginKind.Stored, slot)
            : state.Dereferenced.Contains(slot) || HoldsNonNull(slot, facts) ? AddressOrigin.NonNull
            : new AddressOrigin(AddressOriginKind.Loaded, slot);
        // The slot's own value where the kind is a native int, an address or an int32. Where an int32 is narrower than
        // an address, its uses drop it unless it is a constant (LinearResultReader), since its arithmetic wraps at 2^32.
        return origin with
        {
            Source = slot,
            Value = (pushed is { } kind ? state.Values.Of(slot, kind) : null) ??
                (pushed is CliValueKind.NativeInt or CliValueKind.ManagedAddress or CliValueKind.I4 ? LinearValue.Of(slot) : null),
        };
    }

    // Whether the slot is an argument no caller passes null that the method never stores: it holds what every caller
    // passed throughout.
    private static bool HoldsNonNull((bool IsArgument, int Index) slot, ByRefMethodFacts facts) =>
        slot.IsArgument && facts.NonNullArguments.Contains(slot.Index) && !facts.Stores.ContainsKey(slot);
}
