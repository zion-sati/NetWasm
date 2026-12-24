// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops.InvariantSlots;

internal interface IInvariantSlotDescriber
{
    // The test of one slot, or null where a slot read through an address has no type the mark can take. `storeBlocks`
    // is read only for an object slot the method stores.
    InvariantSlot? Describe(CilMethodBody body, Slot slot, bool address, IReadOnlyDictionary<Slot, List<int>> stores,
        Func<StoreBlockIndex> storeBlocks, int conditionBlock);
}
