// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FreshObjects;

// The instruction that pushes what a field read would: a constant, or a load of a local or argument.
internal readonly record struct FreshFieldLoad(CilOperation Operation, CilOperand Operand);
