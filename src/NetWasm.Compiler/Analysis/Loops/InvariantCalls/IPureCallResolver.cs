// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantCalls;

internal interface IPureCallResolver
{
    // What a call of a pure Math or MathF function calls; null for any other instruction.
    MethodInstanceModel? Resolve(CilInstruction instruction);
}
