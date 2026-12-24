// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits;

// Per local, whether every instruction that names it is the store or the address of a ValueTask ConfigureAwait
// pattern (`stloc v; ldloca v; ldc.i4 b; call ValueTask.ConfigureAwait(bool)`): one pass to count each local's
// uses, one to count its pattern uses.
internal sealed class ConfiguringLocalFinder : IConfiguringLocalFinder
{
    public bool[] Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var uses = new int[body.Locals.Length];
        var patternUses = new int[body.Locals.Length];
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index] is not
                {
                    Operation: CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress,
                    Operand: CilOperand.Index { Value: var local },
                } || (uint)local >= (uint)uses.Length)
            {
                continue;
            }
            uses[local]++;
            if (instructions[index].Operation == CilOperation.StoreLocal && index + 3 < instructions.Length &&
                instructions[index + 1] is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var address } } &&
                address == local &&
                instructions[index + 2].Operation == CilOperation.LoadInt32 &&
                instructions[index + 3] is
                {
                    Operation: CilOperation.Call or CilOperation.CallVirtual,
                    Operand: CilOperand.MethodInstance { Value.Definition.Name: "ConfigureAwait" },
                })
            {
                patternUses[local] += 2;
            }
        }
        var configuring = new bool[uses.Length];
        for (var local = 0; local < uses.Length; local++) configuring[local] = uses[local] > 0 && uses[local] == patternUses[local];
        return configuring;
    }
}
