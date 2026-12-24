// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional.TopTested;

internal interface ILoopPathTracer
{
    // What one iteration runs, from the target of the branch at index jump back to it; null when that is no loop entered
    // only there, or one with more than one way through that comes back.
    IReadOnlyList<LoopStep>? Trace(CilMethodBody method, BranchEntries entries, int jump);
}
