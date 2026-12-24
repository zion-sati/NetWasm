// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis;

// Where a call compares a literal it can take: the literal's index, the comparison and whether the literal is on the right.
internal readonly record struct OrdinalLiteralSite(int Literal, int Comparison, bool Right);
