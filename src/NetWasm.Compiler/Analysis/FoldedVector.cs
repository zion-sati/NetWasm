// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A constant vector made of the last Operands constants before a call.
internal readonly record struct FoldedVector(CilOperand.VectorBytes Value, int Operands);
