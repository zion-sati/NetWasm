// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal interface IConditionalLoopReader
{
    // The loop entered by the branch at index jump; null when there is none of the reader's form. Locals its preparation
    // defines count from nextLocal.
    ConditionalLoop? Read(CilMethodBody method, BranchEntries entries, int jump, int nextLocal);
}
