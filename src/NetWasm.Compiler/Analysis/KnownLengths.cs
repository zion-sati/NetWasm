// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The values instructions push where the body fixes them: integers from 0 to int.MaxValue, which every conversion
// of 32 bits or more and to the target's native size keeps and no sum, product or shift of them wraps, and literal
// strings, whose Length is an integer. A dup pushes its operand. A followed local's load reads the value every store
// reaching it gives, and a value on the stack as a block begins is the one every path into the block brings. Each
// instruction and each such value is valued once, a value that depends on itself is unknown (as one a loop brings
// back to its head), and no chain of more than MaximumDepth instructions or blocks is followed.
internal sealed class KnownLengths(
    StackSlotProducers producers,
    ControlFlowGraph graph,
    IReadOnlyDictionary<int, ImmutableArray<int>>? stores,
    Func<CilInstruction, bool> isLiteralLength)
{
    private const int MaximumDepth = 32;

    private readonly StackSlotProducers _producers = producers;
    private readonly IReadOnlyDictionary<int, ImmutableArray<int>>? _stores = stores;
    private readonly Func<CilInstruction, bool> _isLiteralLength = isLiteralLength;
    private readonly ImmutableArray<CilInstruction> _instructions = producers.Body.Instructions;
    private readonly Dictionary<int, int> _indices = Indices(producers.Body.Instructions);
    private readonly Dictionary<int, object?> _values = [];
    private readonly ControlFlowGraph _graph = graph;
    private readonly Dictionary<int, BasicBlock> _blocks = Blocks(graph);
    private readonly Dictionary<(int Block, int Slot), object?> _incoming = [];

    // The values of a body's instructions, its locals followed through their stores and String.Length read off a
    // literal.
    internal static KnownLengths Of(CilMethodBody body, ControlFlowGraph graph, ITypedStackValidator stacks,
        IReachingStores localStores, ICalledMethodResolver calledMethods) =>
        new(new StackSlotProducers(body, stacks.Validate(graph).InstructionEntryStacks), graph,
            localStores.Resolve(graph, Followed(body)), instruction => IsStringLength(calledMethods, instruction));

    // String.Length, which a literal answers.
    internal static bool IsStringLength(ICalledMethodResolver calledMethods, CilInstruction instruction) =>
        instruction.Operation is CilOperation.Call or CilOperation.CallVirtual &&
        calledMethods.Resolve(instruction) is
        {
            DeclaringType.CanonicalName: "primitive:string",
            Definition: { Name: "get_Length", IsStatic: false },
        };

    internal long? OnTopAt(int consumer) => Operand(consumer, 1, 0) as long?;

    // The literal string on top of the consumer's entry stack; null where the body does not fix it.
    internal string? LiteralOnTopAt(int consumer) => Operand(consumer, 1, 0) as string;

    // The integer and reference locals whose address the body never takes, so only their stores write them.
    private static HashSet<int> Followed(CilMethodBody body)
    {
        var followed = new HashSet<int>();
        for (var local = 0; local < body.Locals.Length; local++)
        {
            if (body.Locals[local] is CliValueKind.I4 or CliValueKind.I8 or CliValueKind.NativeInt or CliValueKind.ManagedReference)
            {
                followed.Add(local);
            }
        }
        foreach (var instruction in body.Instructions)
        {
            if (instruction is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } })
            {
                followed.Remove(local);
            }
        }
        return followed;
    }

    private static Dictionary<int, int> Indices(ImmutableArray<CilInstruction> instructions)
    {
        var indices = new Dictionary<int, int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++)
        {
            indices[instructions[index].Offset] = index;
        }
        return indices;
    }

    // Each instruction's block, by the instruction's offset.
    private static Dictionary<int, BasicBlock> Blocks(ControlFlowGraph graph)
    {
        var blocks = new Dictionary<int, BasicBlock>();
        foreach (var block in graph.Blocks)
        {
            foreach (var instruction in block.Instructions)
            {
                blocks[instruction.Offset] = block;
            }
        }
        return blocks;
    }

    // A long or a string; null where unknown.
    private object? Value(int index, int depth)
    {
        if (_values.TryGetValue(index, out var known))
        {
            return known;
        }
        // Unknown while it is valued, so a value that depends on itself is unknown.
        _values[index] = null;
        var value = depth > MaximumDepth ? null : Compute(index, depth + 1);
        _values[index] = value;
        return value;
    }

    private object? Compute(int index, int depth)
    {
        var instruction = _instructions[index];
        object? result = instruction switch
        {
            { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var constant } } => (long)constant,
            { Operation: CilOperation.LoadInt64, Operand: CilOperand.ConstantI8 { Value: var constant } } => constant,
            { Operation: CilOperation.LoadString, Operand: CilOperand.UserString { Value: var literal } } => literal,
            {
                Operation: CilOperation.ConvertInt32 or CilOperation.ConvertInt32Unsigned or CilOperation.ConvertInt64 or
                CilOperation.ConvertInt64Unsigned or CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt
            } or
            { Operation: CilOperation.ConvertNumeric, Operand: CilOperand.NumericConversion { BitWidth: 0 or >= 32 } } =>
                Operand(index, 1, depth) as long?,
            { Operation: CilOperation.Add or CilOperation.AddChecked or CilOperation.AddCheckedUnsigned } =>
                (Operand(index, 2, depth) as long?) + (Operand(index, 1, depth) as long?),
            { Operation: CilOperation.Multiply or CilOperation.MultiplyChecked or CilOperation.MultiplyCheckedUnsigned } =>
                (Operand(index, 2, depth) as long?) * (Operand(index, 1, depth) as long?),
            { Operation: CilOperation.ShiftLeft } => Operand(index, 1, depth) is long amount and <= 30
                ? (Operand(index, 2, depth) as long?) << (int)amount
                : null,
            { Operation: CilOperation.Duplicate } => Operand(index, 1, depth),
            { Operation: CilOperation.LoadLocal } => Stored(instruction.Offset, depth),
            _ when _isLiteralLength(instruction) => Operand(index, 1, depth) is string literal ? (long)literal.Length : null,
            _ => null,
        };
        return result is string or long and >= 0 and <= int.MaxValue ? result : null;
    }

    // The value every store that reaches the load gives.
    private object? Stored(int load, int depth)
    {
        if (_stores is null || !_stores.TryGetValue(load, out var reaching) || reaching.IsEmpty)
        {
            return null;
        }
        object? value = null;
        foreach (var store in reaching)
        {
            if (store == ReachingStores.Entry || Operand(_indices[store], 1, depth) is not { } stored ||
                value is not null && !value.Equals(stored))
            {
                return null;
            }
            value = stored;
        }
        return value;
    }

    // The value of the operand `fromTop` deep in the instruction's entry stack (1 is the top), which validation
    // found holds it; an instruction no path reaches has no stack.
    private object? Operand(int consumer, int fromTop, int depth)
    {
        var offset = _instructions[consumer].Offset;
        return _producers.Stacks.TryGetValue(offset, out var stack)
            ? Slot(_blocks[offset], consumer - 1, stack.Length, stack.Length - fromTop, depth)
            : null;
    }

    // The value in `slot` of the stack `after` deep that the block's instruction at `last` leaves.
    private object? Slot(BasicBlock block, int last, int after, int slot, int depth) =>
        _producers.FindInBlock(_indices[block.StartOffset], last, after, slot, duplicates: true) switch
        {
            ({ } producer, _) => Value(producer, depth),
            (_, true) => Incoming(block, slot, depth),
            _ => null,
        };

    // The value in `slot` that every path into the block brings, from the end of each block before it that runs.
    private object? Incoming(BasicBlock block, int slot, int depth)
    {
        if (_incoming.TryGetValue((block.Index, slot), out var known))
        {
            return known;
        }
        // Unknown while it is valued, so a value that depends on itself is unknown.
        _incoming[(block.Index, slot)] = null;
        object? value = null;
        if (depth <= MaximumDepth)
        {
            var after = _producers.Stacks[block.StartOffset].Length;
            foreach (var index in _graph.Predecessors[block.Index])
            {
                if (!_graph.ReachableBlocks.Contains(index))
                {
                    continue;
                }
                var predecessor = _graph.Blocks[index];
                var brought = Slot(predecessor, _indices[predecessor.Terminator.Offset], after, slot, depth + 1);
                if (brought is null || value is not null && !value.Equals(brought))
                {
                    value = null;
                    break;
                }
                value = brought;
            }
        }
        _incoming[(block.Index, slot)] = value;
        return value;
    }
}
