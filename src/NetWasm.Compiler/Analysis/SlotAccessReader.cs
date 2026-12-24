// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis;

// What an instruction does to a local or an argument.
internal enum SlotAccessKind
{
    Load,
    Store,
    Address,
}

// The local or argument an instruction reaches, and how.
internal readonly record struct SlotAccess(Slot Slot, SlotAccessKind Kind);

internal interface ISlotAccessReader
{
    // The local or argument the instruction loads, stores or takes the address of; null for any other instruction.
    SlotAccess? Read(CilInstruction instruction);
}

// ldloc, stloc and ldloca reach a local; ldarg, starg and ldarga an argument, numbered as the IL numbers them, so an
// instance method's `this` is argument 0. The decoder rejects jmp and arglist, so no other instruction reads or writes
// an argument, and none but these three a local.
internal sealed class SlotAccessReader : ISlotAccessReader
{
    private static readonly FrozenDictionary<CilOperation, (bool IsArgument, SlotAccessKind Kind)> Accesses =
        new Dictionary<CilOperation, (bool, SlotAccessKind)>
        {
            [CilOperation.LoadLocal] = (false, SlotAccessKind.Load),
            [CilOperation.StoreLocal] = (false, SlotAccessKind.Store),
            [CilOperation.LoadLocalAddress] = (false, SlotAccessKind.Address),
            [CilOperation.LoadArgument] = (true, SlotAccessKind.Load),
            [CilOperation.StoreArgument] = (true, SlotAccessKind.Store),
            [CilOperation.LoadArgumentAddress] = (true, SlotAccessKind.Address),
        }.ToFrozenDictionary();

    public SlotAccess? Read(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return Accesses.TryGetValue(instruction.Operation, out var access)
            ? new SlotAccess((access.IsArgument, ((CilOperand.Index)instruction.Operand).Value), access.Kind)
            : null;
    }
}
