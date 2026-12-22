// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.IdempotentLoops;

internal interface IBlockWriteOperandReader
{
    // Where a block write's operands are, or null for any other instruction.
    BlockWriteOperands? Read(CilInstruction instruction);
}
