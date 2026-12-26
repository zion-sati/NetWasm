// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

internal static class ShownBodies
{
    // The operations, with their locals and arguments, and their branches' targets.
    internal static string Show(CilMethodBody body) => string.Join(" ", body.Instructions.Select(static instruction => instruction.Operand switch
    {
        CilOperand.Index { Value: var index } => $"{instruction.Operation}:{index}",
        CilOperand.BranchTarget { Offset: var target } => $"{instruction.Operation}->{target}",
        _ => $"{instruction.Operation}",
    }));
}
