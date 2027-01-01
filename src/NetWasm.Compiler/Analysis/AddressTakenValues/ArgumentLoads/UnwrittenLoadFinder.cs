// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;

// A variable whose address goes anywhere but into an access of it, as to a call or into another local, may be written by
// anything after that.
internal sealed class UnwrittenLoadFinder : IUnwrittenLoadFinder
{
    public ImmutableHashSet<int> Find(AddressedBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Body.Instructions;
        var written = new HashSet<int>();
        var shared = new HashSet<Slot>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (VariableAddress.Of(instructions[index]) is { } addressed)
            {
                if (body.Origins.ConsumersOf(index) is not { } consumers || consumers.Any(consumer => AccessOf(body, index, consumer) == Access.Other))
                {
                    shared.Add(addressed);
                    continue;
                }
                foreach (var consumer in consumers.Where(consumer => AccessOf(body, index, consumer) == Access.Write)) AddLoadsUnder(consumer, addressed);
            }
            else if (Stored(instructions[index]) is { } stored)
            {
                AddLoadsUnder(index, stored);
            }
        }
        return
        [
            .. Enumerable.Range(0, instructions.Length).Where(index =>
                Loaded(instructions[index]) is { } loaded && !shared.Contains(loaded) && !written.Contains(index)),
        ];

        // Those whose value is on the stack where the variable is written.
        void AddLoadsUnder(int index, Slot variable) => written.UnionWith(body.Origins.Producers[index]
            .Where(producer => producer >= 0 && Loaded(instructions[producer]) == variable));
    }

    private enum Access
    {
        Read,
        Write,
        Other,
    }

    private static Access AccessOf(AddressedBody body, int address, int consumer)
    {
        var instruction = body.Body.Instructions[consumer];
        var depth = body.Validated.InstructionEntryStacks[instruction.Offset].Length;
        return instruction.Operation switch
        {
            CilOperation.LoadField or CilOperation.LoadObject => Access.Read,
            CilOperation.InitializeObject => Access.Write,
            // The address stored through, and not the value stored.
            CilOperation.StoreField or CilOperation.StoreObject when body.Origins.Producer(consumer, depth - 1) != address => Access.Write,
            _ => Access.Other,
        };
    }

    private static Slot? Loaded(CilInstruction instruction) =>
        Named(instruction, CilOperation.LoadLocal, CilOperation.LoadArgument);

    private static Slot? Stored(CilInstruction instruction) =>
        Named(instruction, CilOperation.StoreLocal, CilOperation.StoreArgument);

    private static Slot? Named(CilInstruction instruction, CilOperation local, CilOperation argument) =>
        instruction.Operand is CilOperand.Index { Value: var index } && (instruction.Operation == local || instruction.Operation == argument)
            ? (instruction.Operation == argument, index)
            : null;
}
