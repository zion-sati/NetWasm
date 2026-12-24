// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

internal sealed class TemporaryLocalFinder : ITemporaryLocalFinder
{
    public bool[] Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var paired = new bool[body.LocalSignatureTypes.Length];
        Array.Fill(paired, true);
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index] is not
                {
                    Operation: CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress,
                    Operand: CilOperand.Index { Value: var local },
                } || (uint)local >= (uint)paired.Length)
            {
                continue;
            }
            var pairs = instructions[index].Operation switch
            {
                CilOperation.StoreLocal => index + 1 < instructions.Length &&
                    instructions[index + 1] is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var next } } &&
                    next == local,
                CilOperation.LoadLocalAddress => index > 0 &&
                    instructions[index - 1] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var previous } } &&
                    previous == local,
                _ => false,
            };
            if (!pairs) paired[local] = false;
        }
        return paired;
    }
}
