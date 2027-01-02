// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.Elementwise;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// A fold matching iterations make. Checked: its addition throws on signed overflow. Widens: it adds 32-bit lanes, sign
// extended, to a 64-bit local. A checked fold adds its value times Factor, which is not 0, and that multiplication throws on
// overflow too.
internal sealed record GuardedFold(Fold Fold, bool Checked, bool Widens, int Factor);
