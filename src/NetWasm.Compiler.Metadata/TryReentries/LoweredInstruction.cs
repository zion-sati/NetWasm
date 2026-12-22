// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.TryReentries;

// An instruction of the lowered body before it has its place there. One the lowering adds has no call site.
internal readonly record struct LoweredInstruction(CilOperation Operation, CilOperand Operand, long CallSite = 0);
