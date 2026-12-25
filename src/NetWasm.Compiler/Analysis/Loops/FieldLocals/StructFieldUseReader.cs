// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// Runs each reachable block once over a stack that knows only the addresses followed. A block starts with what its one
// predecessor leaves; an address left where paths join, or taken by an instruction not named here or as the address of
// another type than its own (IPartAccessDecider), is kept.
internal sealed class StructFieldUseReader(
    IControlFlowGraphBuilder graphs,
    IStackEffectResolver effects,
    ICalledMethodResolver calledMethods,
    IAccessedFieldReader fields,
    IPartAccessDecider parts) : IStructFieldUseReader
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IStackEffectResolver _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IAccessedFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IPartAccessDecider _parts = parts ?? throw new ArgumentNullException(nameof(parts));

    public ImmutableArray<StructFieldUse> Read(CilMethodBody body, CilOperation address, IReadOnlyDictionary<int, CliTypeIdentity> variables)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(variables);
        var graph = _graphs.Build(body);
        var indices = Enumerable.Range(0, body.Instructions.Length).ToDictionary(index => body.Instructions[index].Offset);
        var uses = ImmutableArray.CreateBuilder<StructFieldUse>();
        var pending = new Stack<(int Block, ImmutableStack<Address?> Entry)>(graph.ReachableBlocks
            .Where(block => graph.SolePredecessor(block) is null)
            .Order()
            .Select(static block => (block, ImmutableStack<Address?>.Empty)));
        while (pending.TryPop(out var next))
        {
            var stack = next.Entry;
            var last = 0;
            foreach (var instruction in graph.GetBlock(next.Block).Instructions)
            {
                last = indices[instruction.Offset];
                stack = instruction.Operation == address && instruction.Operand is CilOperand.Index { Value: var variable } &&
                    variables.TryGetValue(variable, out var type)
                    ? stack.Push(new(variable, new([]), type))
                    : Step(instruction, last, stack, uses);
            }
            foreach (var successor in graph.Successors[next.Block])
            {
                if (graph.SolePredecessor(successor) == next.Block) pending.Push((successor, stack));
                else Keep(stack, last, uses);
            }
        }
        return uses.ToImmutable();
    }

    private ImmutableStack<Address?> Step(
        CilInstruction instruction, int index, ImmutableStack<Address?> stack, ImmutableArray<StructFieldUse>.Builder uses)
    {
        if ((_effects.Resolve(instruction) ?? CilStackEffects.OfControlTransfer(instruction)) is not { } effect)
        {
            Keep(stack, index, uses);
            return [];
        }
        // The operands in the order they were pushed.
        var operands = new Address?[effect.Pops];
        for (var operand = effect.Pops - 1; operand >= 0; operand--)
        {
            if (!stack.IsEmpty) stack = stack.Pop(out operands[operand]);
        }
        for (var operand = 0; operand < operands.Length; operand++)
        {
            if (operands[operand] is { } taken && UseOf(instruction, operand, taken, index) is { } use) uses.Add(use);
        }
        for (var pushed = 0; pushed < effect.Pushes; pushed++) stack = stack.Push(Pushed(instruction, operands));
        return stack;
    }

    // What the instruction does with the address among its operands; null where it only moves or drops it.
    private StructFieldUse? UseOf(CilInstruction instruction, int operand, Address address, int index)
    {
        if (!_parts.StaysWithin(instruction, operand, address.Type)) return Use(StructFieldUseKind.Kept, address.Path);
        return (instruction.Operation, operand) switch
        {
            (CilOperation.Duplicate or CilOperation.Pop or CilOperation.LoadFieldAddress, _) => null,
            (CilOperation.LoadField, _) => Use(StructFieldUseKind.Read, Inner(address, instruction).Path),
            (CilOperation.LoadObject, _) or (CilOperation.CopyObject, 1) => Use(StructFieldUseKind.Read, address.Path),
            (CilOperation.StoreField, 0) => Use(StructFieldUseKind.Written, Inner(address, instruction).Path),
            (CilOperation.StoreObject or CilOperation.CopyObject or CilOperation.InitializeObject, 0) =>
                Use(StructFieldUseKind.Written, address.Path),
            (CilOperation.Call, _) when _calledMethods.Resolve(instruction) is { } callee =>
                Use(StructFieldUseKind.Passed, address.Path) with { Callee = callee, Argument = operand },
            _ => Use(StructFieldUseKind.Kept, address.Path),
        };

        StructFieldUse Use(StructFieldUseKind kind, FieldPath path) => new(kind, address.Variable, path, index);
    }

    private Address? Pushed(CilInstruction instruction, Address?[] operands) => instruction.Operation switch
    {
        CilOperation.Duplicate => operands[0],
        CilOperation.LoadFieldAddress when operands[0] is { } container => Inner(container, instruction),
        _ => null,
    };

    private Address Inner(Address container, CilInstruction field) =>
        container with { Path = new(container.Path.Fields.Add(field.Operand)), Type = _fields.Read(field).Type };

    private static void Keep(ImmutableStack<Address?> stack, int index, ImmutableArray<StructFieldUse>.Builder uses)
    {
        foreach (var value in stack)
        {
            if (value is { } address) uses.Add(new(StructFieldUseKind.Kept, address.Variable, address.Path, index));
        }
    }

    private readonly record struct Address(int Variable, FieldPath Path, CliTypeIdentity Type);
}
