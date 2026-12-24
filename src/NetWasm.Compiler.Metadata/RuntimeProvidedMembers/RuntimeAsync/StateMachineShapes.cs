// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;

// What an instruction of Roslyn's async state machines is.
internal static class StateMachineShapes
{
    internal static bool IsThis(CilInstruction instruction) =>
        instruction is { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: 0 } };

    internal static bool IsBuilderCall(CilInstruction instruction, string name) =>
        instruction is { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance { Value: var method } } &&
        method.Definition.Name == name &&
        (AsyncMethodBuilders.TakesBuilder(method.DeclaringType) || AsyncMethodBuilders.TakesIteratorBuilder(method.DeclaringType));
}
