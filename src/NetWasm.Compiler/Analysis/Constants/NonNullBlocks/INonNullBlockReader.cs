// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0


namespace NetWasm.Compiler.Analysis.Constants.NonNullBlocks;

internal interface INonNullBlockReader
{
    // Runs the block's instructions over what it starts with.
    NonNullBlockOutcome Read(NonNullBody body, int block, NonNullBlockEntry entry);
}
