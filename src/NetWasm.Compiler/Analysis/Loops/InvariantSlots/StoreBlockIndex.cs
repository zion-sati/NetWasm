// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops.InvariantSlots;

// The dominator tree's walk, and the positions in it of the blocks that store each slot, sorted.
internal sealed record StoreBlockIndex(DominatorTreeWalk Walk, IReadOnlyDictionary<Slot, int[]> Blocks);
