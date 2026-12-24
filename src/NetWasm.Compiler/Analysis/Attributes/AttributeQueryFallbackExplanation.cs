// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Attributes;

// Why the compile did not answer an attribute query, what the query does instead, and what would let it be answered.
internal sealed record AttributeQueryFallbackExplanation(string Reason, string Outcome, string Remedy);
