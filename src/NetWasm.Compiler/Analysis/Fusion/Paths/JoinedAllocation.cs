// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

// Where a new object, on top of the stack, meets what other paths bring: the index of its path's last instruction before
// the join, and of the join's first.
internal readonly record struct JoinedAllocation(int End, int Join);
