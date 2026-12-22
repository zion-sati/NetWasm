// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Quotients;

// A division whose quotient a remainder may take, and the type of the quotient.
internal readonly record struct QuotientDivision(QuotientKey Key, CliValueKind Kind);
