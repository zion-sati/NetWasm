// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

internal interface IRareLoopInstructionFinder
{
    // By instruction, from the one after the loop's jump: whether an iteration of the loop, and of every loop inside it the
    // instruction is in, can go by without it.
    bool[] Find(LoopFieldMethod method, RoslynLoop loop);
}
