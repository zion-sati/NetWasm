// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantExpressions;

// A run an expression can move: where it ends (exclusive), the value it leaves and the most it holds on the stack.
internal sealed record InvariantExpression(int Last, CliValueKind Kind, int Height);
