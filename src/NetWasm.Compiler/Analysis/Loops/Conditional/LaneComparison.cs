// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.Elementwise;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// A comparison of two values each iteration computes, integers as signed ones: a reader flips both sides' sign bits for
// an unsigned comparison. Unordered: it also holds when either floating value is NaN, as IL's .un branches do for
// floating operands.
internal sealed record LaneComparison(ComparisonRelation Relation, bool Unordered, ElementwiseNode Left, ElementwiseNode Right);
