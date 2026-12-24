// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Arrays;

// The bound a block's branch gives along one of its edges, and the block that edge reaches.
internal readonly record struct ArrayIndexGuard(int Successor, ArrayIndexBound Bound);
