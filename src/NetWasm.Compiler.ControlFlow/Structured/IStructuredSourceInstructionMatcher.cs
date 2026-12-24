// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal interface IStructuredSourceInstructionMatcher
{
    // Fails unless the instruction is the source instruction at its offset.
    void Match(CilInstruction instruction, StructuredSourceIndex index);
}
