// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Quotients;

// The two operands a division or remainder reads, and whether as unsigned integers.
internal readonly record struct QuotientKey(QuotientOperand Dividend, QuotientOperand Divisor, bool Unsigned);
