// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;

internal interface IHeldSlotResolver
{
    // The slot the producer loaded, when it still holds that value where the consumer starts.
    Slot? Resolve(HeldSlots slots, int? producer, int consumer);
}
