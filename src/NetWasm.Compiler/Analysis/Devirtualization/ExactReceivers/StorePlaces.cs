// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

// The block each instruction is in, by offset, and the blocks that dominate each block.
internal sealed record StorePlaces(IReadOnlyDictionary<int, int> Blocks, DominatorTree Dominators);
