// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// What a comparison asks of its operands. IL's .un tests compare integers as unsigned and hold for floating operands when either
// is NaN; whether this one does either is read from the test, and only the one for the operands' kind applies.
internal readonly record struct ComparisonTest(ComparisonRelation Relation, bool UnsignedIntegers, bool Unordered);
