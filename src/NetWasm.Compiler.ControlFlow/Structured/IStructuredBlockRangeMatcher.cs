// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal interface IStructuredBlockRangeMatcher
{
    // Fails unless the block's instructions, then its exit's instruction if it has one, are exactly the source
    // instructions of its offset range, and the range is not empty.
    void Match(StructuredBlockDefinition block, CilInstruction? exitInstruction, StructuredSourceIndex index);
}
