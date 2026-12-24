// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;

// A block's signed branch on `index < length` or `index < length - lookahead`, or a reverse of it: the bound it gives along
// the edge to the successor, if the index is not below zero there. IndexFromTop is the index's place on the branch's stack.
internal readonly record struct SignedLengthGuard(int Block, CilInstruction Branch, int IndexFromTop, ArrayIndexGuard Guard);
