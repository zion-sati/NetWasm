// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal interface IStructuredSourceInstructionFinder
{
    // The source instruction at the offset; fails when the stream has none.
    CilInstruction Find(int offset, StructuredSourceIndex index);
}
