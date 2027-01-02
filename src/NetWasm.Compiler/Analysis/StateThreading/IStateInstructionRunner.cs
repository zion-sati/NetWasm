// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal interface IStateInstructionRunner
{
    // Runs one instruction of a block: true when done, false when the state cannot be followed through it, and null when it
    // is another runner's to run, which leaves the walk as it was.
    bool? Run(StateWalk walk, CilInstruction instruction);
}
