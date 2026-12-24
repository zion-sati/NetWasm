// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0


namespace NetWasm.Compiler.Analysis.Ranges;

// A method's slots: its arguments first, then its locals, each with the values it can hold when it is followed.
internal sealed record RangeSlotPlan(int Arguments, IntegerRange?[] Bounds);
