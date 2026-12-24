// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops;

internal interface ILoopExitFinder
{
    // Whether each instruction of the loop after its entry jump leaves it on every path from it, so nothing it changes
    // is read in the loop again: it returns, throws, or falls or branches to such an instruction or out of the loop,
    // and lies in the entry jump's protected blocks, so that whatever it throws is caught outside the loop. A handler's
    // own instructions and a backward branch never count.
    bool[] Find(MethodBranchLayout layout, RoslynLoop loop);
}
