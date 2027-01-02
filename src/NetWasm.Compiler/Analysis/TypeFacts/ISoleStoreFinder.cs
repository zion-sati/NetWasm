// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.TypeFacts;

internal interface ISoleStoreFinder
{
    // The index of the one store of each local that has one, not counting stores of ldnull: a load of the local reads
    // that store's value or null, whichever path reaches it. A local whose address the body takes has none.
    IReadOnlyDictionary<int, int> Find(ValidatedControlFlowGraph validated, StackSlotOrigins origins);
}
