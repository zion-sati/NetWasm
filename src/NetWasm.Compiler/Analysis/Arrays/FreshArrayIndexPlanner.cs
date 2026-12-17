// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

// An array initializer or a collection expression stores each element of an array it has just allocated with a
// constant length, at a constant index: the array is not null, and the index is below the length, which an array keeps
// for life. Within a block, a stack slot holds such an array until it is consumed, and a local until it is stored again;
// a local whose address the method takes is not followed. Values an instruction leaves below its operands are kept
// across it: a call pops its arguments and pushes at most its result.
internal sealed class FreshArrayIndexPlanner : IArrayBoundsCheckEliminationPlanner
{
    public ImmutableHashSet<int> Plan(ValidatedControlFlowGraph controlFlow)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        var graph = controlFlow.Graph;
        var exposed = graph.MethodBody.Instructions
            .Where(instruction => instruction.Operation == CilOperation.LoadLocalAddress)
            .Select(instruction => ((CilOperand.Index)instruction.Operand).Value)
            .ToHashSet();
        var accesses = ImmutableHashSet.CreateBuilder<int>();
        var slots = new List<Fact>();
        var locals = new Dictionary<int, int>();
        foreach (var block in graph.Blocks)
        {
            slots.Clear();
            locals.Clear();
            var opaque = false;
            foreach (var instruction in block.Instructions)
            {
                // A block the method never reaches has no entry stacks.
                if (!controlFlow.InstructionEntryStacks.TryGetValue(instruction.Offset, out var stack)) break;
                if (opaque) Settle(slots, stack.Length);
                // A block entered with values on the stack knows nothing of them.
                if (slots.Count != stack.Length)
                {
                    slots.Clear();
                    slots.AddRange(Enumerable.Repeat(Fact.Unknown, stack.Length));
                }
                if (InBounds(instruction, slots)) accesses.Add(instruction.Offset);
                opaque = !Track(instruction, slots, locals, exposed);
            }
        }
        return accesses.ToImmutable();
    }

    // An element access whose array is fresh and whose index, an int32 constant, is below its length.
    private static bool InBounds(CilInstruction instruction, List<Fact> slots)
    {
        var operands = instruction.Operation switch
        {
            CilOperation.LoadArrayElement or CilOperation.LoadArrayElementReference or
                CilOperation.LoadArrayElementAddress => 2,
            CilOperation.StoreArrayElement or CilOperation.StoreArrayElementReference => 3,
            _ => 0,
        };
        return operands != 0 &&
            slots[^operands] is { Length: { } length } &&
            slots[^(operands - 1)] is { Constant: { } index } &&
            index >= 0 && index < length;
    }

    // Applies the instruction to the slots and locals; false when its effect on the stack is not known here, so the
    // next instruction's entry stack settles it.
    private static bool Track(CilInstruction instruction, List<Fact> slots, Dictionary<int, int> locals, HashSet<int> exposed)
    {
        switch (instruction.Operation)
        {
            case CilOperation.LoadInt32 when instruction.Operand is CilOperand.ConstantI4 constant:
                slots.Add(new(constant.Value, null));
                return true;
            case CilOperation.NewArray:
                // A negative count throws; its length proves no index, since none is both >= 0 and below it.
                slots[^1] = new(null, slots[^1].Constant);
                return true;
            case CilOperation.Duplicate:
                slots.Add(slots[^1]);
                return true;
            case CilOperation.LoadLocal:
                slots.Add(locals.TryGetValue(((CilOperand.Index)instruction.Operand).Value, out var held)
                    ? new(null, held)
                    : Fact.Unknown);
                return true;
            case CilOperation.StoreLocal:
                var local = ((CilOperand.Index)instruction.Operand).Value;
                if (slots[^1] is { Length: { } stored } && !exposed.Contains(local)) locals[local] = stored;
                else locals.Remove(local);
                slots.RemoveAt(slots.Count - 1);
                return true;
        }
        if (CilStackEffects.Of(instruction) is not var (pops, pushes)) return false;
        slots.RemoveRange(slots.Count - pops, pops);
        slots.AddRange(Enumerable.Repeat(Fact.Unknown, pushes));
        return true;
    }

    // After an instruction whose effect is not known here: it pushes at most one value, so all but the top of the
    // next entry stack lay below its operands, untouched.
    private static void Settle(List<Fact> slots, int depth)
    {
        if (depth == 0)
        {
            slots.Clear();
            return;
        }
        slots.RemoveRange(depth - 1, slots.Count - (depth - 1));
        slots.Add(Fact.Unknown);
    }

    // A stack value's constant, or the length of the fresh array it is.
    private readonly record struct Fact(int? Constant, int? Length)
    {
        public static Fact Unknown => default;
    }
}
