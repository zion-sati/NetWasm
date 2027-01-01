// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReturnedArguments;

// A body with where each value on its stack comes from and goes to.
internal sealed record AddressedBody(CilMethodBody Body, ValidatedControlFlowGraph Validated, StackValueOrigins Origins);
