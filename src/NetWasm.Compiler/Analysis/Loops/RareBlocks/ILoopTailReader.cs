// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Loops.RareBlocks;

internal interface ILoopTailReader
{
    // Whether what the loop does from rest up to its closing branch can also be done ahead of the loads, with the test done
    // once more after them.
    bool CanRunAheadOf(MethodBranchLayout layout, RoslynLoop loop, int rest, ImmutableArray<LocalFieldLoad> loads);
}
