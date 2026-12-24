// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0


namespace NetWasm.Compiler.Analysis.Ranges;

// The value is nonzero exactly when Left <Relation> Right holds.
internal sealed record ComparisonTest(RangeComparison Relation, RangeValue Left, RangeValue Right);
