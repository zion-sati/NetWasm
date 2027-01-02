// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// The Vector128 comparison that answers a lane comparison, by the name of its mask form; Complemented when the lanes
// that match are those it leaves clear.
internal readonly record struct LaneComparisonMethod(string Name, bool Complemented);
