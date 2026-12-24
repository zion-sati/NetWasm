// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// Which instructions write a field, static or instance: a store, or its address taken for anything but an immediate
// pop (which only runs a static field's owner's static constructor, or checks an instance field's object for null).
// A store of a null or an int32 0 pushed right before it (past nops, volatile. and unaligned.), where no branch enters
// between the push and the store, writes the default a field starts with: if every store to a field is one, the field
// holds its default in every object, and if one is not, that one is the write. So a flag reset to false where it is
// read (System.Text.Json's pending type classifier) is not written by the reset. A field with initial data is no
// unwritten field's to fold (UnwrittenStaticFieldProgramReducer keeps its loads).
// The unwritten-field folds fold the loads of fields no reachable instruction writes, and a method's contribution
// records the fields it writes, so an edit that adds or removes a write is not served from the last compile.
internal sealed class FieldWriteFinder(IControlTargetFinder targets) : IFieldWriteFinder
{
    private readonly IControlTargetFinder _targets = targets ?? throw new ArgumentNullException(nameof(targets));

    public IReadOnlyList<int> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var writes = new List<int>();
        IReadOnlySet<int>? entered = null;
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            if (Writes(body, index, ref entered)) writes.Add(index);
        }
        return writes;
    }

    // Valid IL never ends a method on an address, so one always follows, and a store follows the value it takes.
    // `entered` is the offsets control enters other than by falling through (IControlTargetFinder), found the first time a
    // store of a default asks for them.
    private bool Writes(CilMethodBody body, int index, ref IReadOnlySet<int>? entered)
    {
        var instructions = body.Instructions;
        return instructions[index].Operation is CilOperation.StoreStaticField or CilOperation.StoreField
            ? !StoresDefault(body, index, ref entered)
            : instructions[index].Operation is CilOperation.LoadStaticFieldAddress or CilOperation.LoadFieldAddress &&
                instructions[index + 1].Operation != CilOperation.Pop;
    }

    private bool StoresDefault(CilMethodBody body, int store, ref IReadOnlySet<int>? entered)
    {
        var instructions = body.Instructions;
        var value = store - 1;
        while (value >= 0 && instructions[value].Operation is CilOperation.Nop or CilOperation.Volatile or CilOperation.Unaligned) value--;
        if (value < 0 || instructions[value] is not ({ Operation: CilOperation.LoadNull } or
            { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: 0 } }))
        {
            return false;
        }

        entered ??= _targets.Find(body);
        for (var after = value + 1; after <= store; after++)
        {
            if (entered.Contains(instructions[after].Offset)) return false;
        }

        return true;
    }
}
