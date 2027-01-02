// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// Length instructions add a value, times Factor, to Local. Checked: they throw on signed overflow. Widens: they sign extend the
// value first.
internal sealed record MarkedAddition(int Local, int Length, bool Checked, bool Widens, int Factor);
