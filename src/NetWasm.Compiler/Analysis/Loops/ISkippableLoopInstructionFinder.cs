// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops;

internal interface ISkippableLoopInstructionFinder
{
    // Whether each instruction of the loop, from the entry jump's successor to the backward branch, can be skipped on
    // an iteration that goes on: one inside the arm of a forward branch that lands in the loop, or in a handler. A
    // branch out of the loop, or to code that leaves it, ends the iteration, so code after it still runs on every
    // iteration but the last. An iteration that goes on passes code that leaves the loop by a branch over it, so that
    // code is in an arm.
    bool[] Find(MethodBranchLayout layout, bool[] handlers, RoslynLoop loop);
}
