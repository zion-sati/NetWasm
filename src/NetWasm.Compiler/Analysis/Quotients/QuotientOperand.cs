// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Quotients;

// A local, an argument or a constant, by the instruction that pushes it.
internal readonly record struct QuotientOperand(CilOperation Operation, long Value);
