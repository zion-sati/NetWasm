// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

internal interface ICaughtInstructionFinder
{
    // For each instruction of the loop, whether code of the loop may run after the instruction throws: a handler, a filter
    // or a finally of a protected block in the loop, and what follows it.
    bool[] Find(CilMethodBody body, RoslynLoop loop);
}
