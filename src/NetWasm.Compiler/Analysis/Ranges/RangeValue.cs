// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0


namespace NetWasm.Compiler.Analysis.Ranges;

// A stack value: its range when it is an integer, and the slot it was loaded from while the slot still holds it.
// Test: what a comparison's result says of its operands, where the value is one.
internal readonly record struct RangeValue(IntegerRange? Range, int Slot, ComparisonTest? Test = null);
