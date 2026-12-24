// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops.InvariantSlots;

internal interface ICheckedSlotAccessFinder
{
    // The accesses the emitters check of a local or argument's value, in instruction order.
    List<CheckedSlotAccess> Find(ValidatedControlFlowGraph controlFlow, IReadOnlySet<Slot> excluded, int[] blockOf);
}
