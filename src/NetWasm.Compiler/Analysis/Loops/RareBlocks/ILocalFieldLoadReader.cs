// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Loops.RareBlocks;

internal interface ILocalFieldLoadReader
{
    // The last loads ahead of the instruction at end, one right after the other and in their order. They do the same in any
    // other order. Nothing branches in between them.
    ImmutableArray<LocalFieldLoad> Read(MethodBranchLayout layout, int end);
}
