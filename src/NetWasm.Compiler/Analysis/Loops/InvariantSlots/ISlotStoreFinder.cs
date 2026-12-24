// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops.InvariantSlots;

internal interface ISlotStoreFinder
{
    // The indices of each slot's stores, in order.
    IReadOnlyDictionary<Slot, List<int>> Find(ImmutableArray<CilInstruction> instructions);
}
