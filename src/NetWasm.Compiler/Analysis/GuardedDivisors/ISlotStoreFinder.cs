// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.GuardedDivisors;

using Slot = (bool Argument, int Index);

internal interface ISlotStoreFinder
{
    // Where each slot is stored, as the sorted places of the blocks that store it; null for a slot whose address the body
    // takes or that a handler or filter stores. A slot never stored is absent.
    Dictionary<Slot, List<int>?> Find(ControlFlowGraph graph, IReadOnlyDictionary<int, int> enter);
}
