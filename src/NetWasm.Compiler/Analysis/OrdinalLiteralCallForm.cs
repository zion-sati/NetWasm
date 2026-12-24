// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis;

// What a call to one of string's comparisons takes: the comparison when the literal is on the right and on the left (none
// where the order matters), whether a StringComparison argument precedes the call, and whether the result is negated.
internal sealed record OrdinalLiteralCallForm(int Right, int? Left, bool Ordinal, bool Negated);
