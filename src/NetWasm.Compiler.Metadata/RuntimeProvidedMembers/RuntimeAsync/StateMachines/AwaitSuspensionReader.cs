// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachineShapes;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

internal sealed class AwaitSuspensionReader : IAwaitSuspensionReader
{
    // How far before the builder call its suspension may start.
    private const int SuspensionReach = 24;

    public AwaitSuspension? Read(ImmutableArray<CilInstruction> instructions, int call, int stateLocal, IReadOnlyDictionary<int, int> positions)
    {
        ArgumentNullException.ThrowIfNull(positions);
        var start = call - 4;
        while (start >= 0 && call - start <= SuspensionReach && !(IsThis(instructions[start]) &&
            instructions[start + 1].Operation == CilOperation.LoadInt32 &&
            instructions[start + 2].Operation == CilOperation.Duplicate &&
            instructions[start + 3] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } } &&
            local == stateLocal))
        {
            start--;
        }
        var leave = call + 1;
        if (start < 3 || call - start > SuspensionReach || leave >= instructions.Length ||
            instructions[leave].Operation != CilOperation.Leave ||
            instructions[start - 1] is not { Operation: CilOperation.BranchIfTrue, Operand: CilOperand.BranchTarget { Offset: var completed } } ||
            instructions[start - 2] is not { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance { Value.Definition.Name: "get_IsCompleted" } } ||
            instructions[start - 3] is not { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var awaiter } } ||
            !positions.TryGetValue(completed, out var resumeEnd) || resumeEnd <= leave)
        {
            return null;
        }
        var getResult = resumeEnd + 1 < instructions.Length && IsThis(instructions[resumeEnd]) ? resumeEnd + 1 : resumeEnd;
        if (getResult + 1 >= instructions.Length ||
            instructions[getResult] is not { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var read } } ||
            read != awaiter ||
            instructions[getResult + 1] is not { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance { Value.Definition.Name: "GetResult" } })
        {
            return null;
        }
        return new(start, awaiter, resumeEnd, getResult);
    }
}
