// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IReachedInstructionFinder
{
    // The instructions control reaches, from the entry and every region entry, and the offsets the branches among them
    // enter, besides the region entries: a branch in code control does not reach enters nothing. Each branch and region
    // entry names an instruction, as the control flow graph builder requires. Each instruction is visited once.
    ReachedInstructions Find(CilMethodBody body);
}
