// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Blocks;

// A body's basic blocks in offset order, and each offset's block index, or -1 where no block starts.
internal sealed record CutBlocks(ImmutableArray<BasicBlock> Blocks, int[] BlockAtOffset);
