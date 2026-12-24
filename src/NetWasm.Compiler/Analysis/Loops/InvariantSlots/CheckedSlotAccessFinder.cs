// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops.InvariantSlots;

internal sealed class CheckedSlotAccessFinder(
    IStackValueOriginAnalysis origins, IObjectReferenceAccesses objectAccesses, bool objects, bool addresses) : ICheckedSlotAccessFinder
{
    private readonly IStackValueOriginAnalysis _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly IObjectReferenceAccesses _objectAccesses = objectAccesses ?? throw new ArgumentNullException(nameof(objectAccesses));

    public List<CheckedSlotAccess> Find(ValidatedControlFlowGraph controlFlow, IReadOnlySet<Slot> excluded, int[] blockOf)
    {
        var instructions = controlFlow.Graph.MethodBody.Instructions;
        var found = new List<CheckedSlotAccess>();
        StackValueOrigins? values = null;
        for (var index = 0; index < instructions.Length; index++)
        {
            var instruction = instructions[index];
            if (!controlFlow.InstructionEntryStacks.TryGetValue(instruction.Offset, out var stack)) continue;
            int depth;
            bool address;
            if (addresses && !CilAddressAccesses.IsUnaligned(instructions, index) &&
                CilAddressAccesses.Depths(instruction.Operation) is [var only] && stack[^only] == CliValueKind.ManagedAddress)
            {
                (depth, address) = (only, true);
            }
            else if (objects && _objectAccesses.Of(instruction) is ({ } objectDepth, true) &&
                stack[^objectDepth] == CliValueKind.ManagedReference)
            {
                (depth, address) = (objectDepth, false);
            }
            else
            {
                continue;
            }
            values ??= _origins.Analyze(controlFlow);
            var producer = values.Producer(index, stack.Length - depth);
            while (producer is { } duplicate && instructions[duplicate].Operation == CilOperation.Duplicate)
            {
                producer = values.Producer(duplicate, values.Producers[duplicate].Length - 1);
            }
            if (producer is { } load && blockOf[load] == blockOf[index] && Loaded(instructions[load]) is { } slot &&
                !excluded.Contains(slot) &&
                !(slot == (true, 0) && address == false && controlFlow.Graph.MethodBody.Method is { IsStatic: false }))
            {
                found.Add(new CheckedSlotAccess(index, slot, address));
            }
        }
        return found;
    }

    private static Slot? Loaded(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index local } => new(false, local.Value),
        { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index argument } => new(true, argument.Value),
        _ => null,
    };
}
