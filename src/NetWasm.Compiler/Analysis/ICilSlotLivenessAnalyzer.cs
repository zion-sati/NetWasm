// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis;

internal interface ICilSlotLivenessAnalyzer
{
    // Where the locals and arguments of a body without switches or protected regions are live, with the index each
    // instruction's offset has.
    CilSlotLiveness Analyze(
        ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, int> indices, IEnumerable<Slot> slots);
}
