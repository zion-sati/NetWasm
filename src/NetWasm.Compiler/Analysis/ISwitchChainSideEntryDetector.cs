// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface ISwitchChainSideEntryDetector
{
    // Whether control can enter the lowered switch chain of `cases` cases starting at `start` anywhere but its first
    // instruction, by the entries of each offset (IBranchEntryCounter).
    bool HasSideEntry(IReadOnlyDictionary<int, int> entries, IReadOnlyList<CilInstruction> instructions, int start, int cases);
}
