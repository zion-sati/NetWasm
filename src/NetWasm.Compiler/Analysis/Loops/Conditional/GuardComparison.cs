// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// What a loop's guard compares in the iterations that match, or one of the things it does. The operands are what the body's
// instructions from Start to End push: two values, or one when the guard compares it AgainstZero.
internal readonly record struct GuardComparison(ComparisonTest Test, int Start, int End, bool AgainstZero);
