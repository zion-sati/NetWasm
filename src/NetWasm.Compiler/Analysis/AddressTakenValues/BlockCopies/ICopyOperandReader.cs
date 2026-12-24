// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;

internal interface ICopyOperandReader
{
    // The destination, source and length of the block copy a consumer takes off a stack of the length, when all three
    // can be traced.
    CopyOperands? Read(CopyScan scan, int consumer, int stackLength);
}
