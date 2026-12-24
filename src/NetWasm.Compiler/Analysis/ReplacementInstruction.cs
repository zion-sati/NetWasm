// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// An instruction a rewrite writes over another: its operation and operand, at the offsets of the one it replaces.
internal readonly record struct ReplacementInstruction(CilOperation Operation, CilOperand Operand);
