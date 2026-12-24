// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// What a loop's guard compares in the iterations that match. IL's .un tests compare integers as unsigned and hold for floating
// operands when either is NaN; whether the matching relation does either is read from the test, and only the one for the
// operands' kind applies. The operands are what the body's first Length instructions push: two values, or one when the guard
// compares it AgainstZero.
internal readonly record struct GuardComparison(ComparisonRelation Relation, bool UnsignedIntegers, bool Unordered, int Length, bool AgainstZero);
