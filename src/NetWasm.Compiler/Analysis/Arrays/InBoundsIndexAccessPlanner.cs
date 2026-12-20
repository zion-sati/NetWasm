// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

// An element access whose index is the result of InBoundsIndex.Of for the array it reads or writes: loop versioning
// marks the indexes of the accesses its test ahead of the loop showed lie within their arrays' bounds, so the access
// fails neither its bounds check nor its null check. The mark names its array by loading it a second time; both loads
// read the same local or argument in one block, with no store to it between them, and the method never takes its
// address, so both are the one value. A mark on another array's index, or on a value the two loads may not share,
// proves nothing.
internal sealed class InBoundsIndexAccessPlanner(
    IStackValueOriginAnalysis origins,
    IRuntimeIntrinsicRegistry intrinsics) : IArrayBoundsCheckEliminationPlanner
{
    private readonly IStackValueOriginAnalysis _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    private readonly record struct Slot(bool IsArgument, int Index);

    public ImmutableHashSet<int> Plan(ValidatedControlFlowGraph controlFlow)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        var graph = controlFlow.Graph;
        var instructions = graph.MethodBody.Instructions;
        if (!instructions.Any(IsMark)) return [];
        var values = _origins.Analyze(controlFlow);
        var exposed = instructions
            .Where(static instruction => instruction.Operation is CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress)
            .Select(static instruction => new Slot(instruction.Operation == CilOperation.LoadArgumentAddress,
                ((CilOperand.Index)instruction.Operand).Value))
            .ToHashSet();
        var indices = new Dictionary<int, int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++) indices[instructions[index].Offset] = index;
        var blockOf = new int[instructions.Length];
        foreach (var block in graph.Blocks)
        {
            foreach (var instruction in block.Instructions) blockOf[indices[instruction.Offset]] = block.Index;
        }
        var proven = ImmutableHashSet.CreateBuilder<int>();
        for (var access = 0; access < instructions.Length; access++)
        {
            var consumed = instructions[access].Operation switch
            {
                CilOperation.LoadArrayElement or CilOperation.LoadArrayElementReference or
                    CilOperation.LoadArrayElementAddress => 2,
                CilOperation.StoreArrayElement or CilOperation.StoreArrayElementReference => 3,
                _ => 0,
            };
            if (consumed == 0 ||
                !controlFlow.InstructionEntryStacks.TryGetValue(instructions[access].Offset, out var stack) ||
                values.Producer(access, stack.Length - consumed) is not { } arrayLoad ||
                values.Producer(access, stack.Length - consumed + 1) is not { } mark ||
                !IsMark(instructions[mark]) ||
                !controlFlow.InstructionEntryStacks.TryGetValue(instructions[mark].Offset, out var markStack) ||
                values.Producer(mark, markStack.Length - 1) is not { } markedLoad ||
                Loaded(instructions[arrayLoad]) is not { } slot ||
                Loaded(instructions[markedLoad]) != slot ||
                exposed.Contains(slot) ||
                blockOf[arrayLoad] != blockOf[markedLoad] ||
                StoredBetween(instructions, slot, Math.Min(arrayLoad, markedLoad), Math.Max(arrayLoad, markedLoad)))
            {
                continue;
            }
            proven.Add(instructions[access].Offset);
        }
        return proven.ToImmutable();
    }

    private bool IsMark(CilInstruction instruction) =>
        instruction is { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance } &&
        _intrinsics.TryGetIntrinsic(CilOperands.MethodKey(instruction.Operand), out var intrinsic) &&
        intrinsic == RuntimeIntrinsic.InBoundsIndex;

    private static Slot? Loaded(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } => new Slot(false, local),
        { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } => new Slot(true, argument),
        _ => null,
    };

    private static bool StoredBetween(ImmutableArray<CilInstruction> instructions, Slot slot, int first, int last)
    {
        for (var index = first + 1; index < last; index++)
        {
            if (instructions[index] is { Operation: CilOperation.StoreLocal or CilOperation.StoreArgument, Operand: CilOperand.Index { Value: var stored } } store &&
                stored == slot.Index && (store.Operation == CilOperation.StoreArgument) == slot.IsArgument)
            {
                return true;
            }
        }
        return false;
    }
}
