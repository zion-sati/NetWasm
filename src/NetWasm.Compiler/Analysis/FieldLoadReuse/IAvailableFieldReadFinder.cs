// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

internal interface IAvailableFieldReadFinder
{
    // The reads, by instruction index, whose field every path to them last read or stored after anything that could
    // change it.
    HashSet<int> Find(
        ControlFlowGraph graph,
        ExceptionalFlow flow,
        ImmutableArray<CilInstruction> instructions,
        IFieldLoadEffects effects,
        FieldLoadAvailability nothing,
        IReadOnlyDictionary<int, int> made,
        IReadOnlyCollection<int> reads);
}
