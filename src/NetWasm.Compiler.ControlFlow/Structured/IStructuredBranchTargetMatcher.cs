// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal interface IStructuredBranchTargetMatcher
{
    // Fails unless the source instruction branches to the start of the target block.
    void Match(CilInstruction instruction, StructuredBlockId target, StructuredMethod method);
}
