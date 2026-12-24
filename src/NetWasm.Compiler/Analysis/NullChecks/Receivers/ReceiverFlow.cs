// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.NullChecks.Receivers;

// The locals and arguments a method exposes by address or stores to, and whether its this still holds the object it was
// given, proven non-null.
internal sealed record ReceiverSlotUses(IReadOnlySet<Slot> Exposed, IReadOnlyDictionary<Slot, int> StoreCounts, bool ThisHolds);

// What a block leaves on its stack so far, and what it last stored to each slot.
internal sealed record BlockOrigins(List<ReceiverOrigin> Stack, Dictionary<Slot, ReceiverOrigin> Stored, int Block);

// An access of a value loaded before its block stored the slot.
internal readonly record struct UnprovenReceiver(int LoadedIn, int Offset, Slot Slot);

// What a walk over a method's blocks gathers.
internal sealed record ReceiverScan(
    ReceiverSlotUses Slots,
    ImmutableHashSet<int>.Builder Proven,
    // Slots stored once, with a constructed object, by block.
    Dictionary<Slot, int> ConstructedStores,
    List<UnprovenReceiver> Unproven,
    // What each visited block leaves on the stack for the blocks it falls or branches into.
    Dictionary<int, List<ReceiverOrigin>> Exits);
