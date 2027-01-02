// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// Where the object a local holds at some point comes from, as far as the point's block tells: the allocation whose newest
// object it is, by number, or what a local held where the block started.
internal readonly record struct LocalOrigin(int? Allocation, BlockLocal Start);
