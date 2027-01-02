// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining;

// Whether a value type's instance method uses its receiver only in place: every load of argument 0 is the address an
// ldfld, stfld or ldobj takes, or that of an ldflda whose field an initobj clears, and the body neither takes argument
// 0's address nor stores to it. Inlined on the address of one of the caller's locals, such a method leaves that local
// only field accesses, so it can split into plain locals; one that passes its receiver on (to a call, a store or a dup)
// passes the local's address in its place.
internal sealed class InPlaceReceiverDecider : IInPlaceReceiverDecider
{
    public bool UsesReceiverInPlace(CilMethodBody body, IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(instructionEntryStacks);
        var instructions = body.Instructions;
        var producers = new StackSlotProducers(body, instructionEntryStacks);
        var loads = 0;
        var inPlace = 0;
        for (var index = 0; index < instructions.Length; index++)
        {
            var instruction = instructions[index];
            if (instruction is
                {
                    Operation: CilOperation.LoadArgumentAddress or CilOperation.StoreArgument,
                    Operand: CilOperand.Index { Value: 0 },
                })
            {
                return false;
            }
            if (IsReceiver(instruction))
            {
                loads++;
            }
            // The address is the top operand of ldfld and ldobj, and the one below the value of stfld.
            var below = instruction.Operation switch
            {
                CilOperation.LoadField or CilOperation.LoadObject => 1,
                CilOperation.StoreField => 2,
                _ => 0,
            };
            if (below > 0 && instructionEntryStacks.TryGetValue(instruction.Offset, out var stack) &&
                producers.Find(index, stack.Length - below) is { } producer && IsReceiver(instructions[producer]) ||
                instruction.Operation == CilOperation.InitializeObject && ClearsReceiverField(producers, index))
            {
                inPlace++;
            }
        }
        return loads == inPlace;
    }

    // Whether the initobj clears a field of the receiver.
    private static bool ClearsReceiverField(StackSlotProducers producers, int clear)
    {
        var instructions = producers.Body.Instructions;
        return producers.FindTop(clear) is { } field && instructions[field].Operation == CilOperation.LoadFieldAddress &&
            producers.FindTop(field) is { } receiver && IsReceiver(instructions[receiver]);
    }

    private static bool IsReceiver(CilInstruction instruction) =>
        instruction is { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: 0 } };
}
