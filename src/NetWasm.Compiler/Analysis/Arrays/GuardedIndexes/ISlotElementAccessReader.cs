// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;

internal interface ISlotElementAccessReader
{
    // The element access at the place, where slots hold its array and its index.
    SlotElementAccess? Read(HeldSlots slots, int place);
}
