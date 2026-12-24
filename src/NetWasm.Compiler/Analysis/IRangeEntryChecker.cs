// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis;

internal interface IRangeEntryChecker
{
    // Whether a branch outside [start, end) lands on an instruction in it.
    bool IsEnteredFromOutside(BranchLandings landings, int start, int end);
}
