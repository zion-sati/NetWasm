// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IRoslynLoopFinder
{
    // The loops of a body that Roslyn lays out as a jump to the test, the body, then the test, in the order of their
    // jumps, each entered only through its jump: the first branch back to the instruction after the jump, at or after
    // the jump's target with no return, throw or leave before it, ends the loop. Each instruction is in at most
    // RoslynLoopFinder.MaximumEnclosingLoops of them, the shortest first, so a pass that walks each loop stays linear in
    // the body; a nest deeper than that loses only its outermost loops.
    IReadOnlyList<RoslynLoop> Find(MethodBranchLayout layout);
}
