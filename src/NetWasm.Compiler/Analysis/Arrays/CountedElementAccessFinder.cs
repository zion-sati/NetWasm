// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface ICountedElementAccessFinder
{
    // The element accesses of a body at an int local plus a constant, of an array a local or argument holds, in order.
    ImmutableArray<CountedElementAccess> Find(ValidatedControlFlowGraph controlFlow, StackValueOrigins values);
}

// An element access at Access (ldelem, ldelema or stelem) of the array ArrayLoad loads from a local or argument, at the
// index the load of Counter at CounterLoad plus Offset pushes, the last instruction of which is IndexEnd; Element is the
// type the slot's declared array type holds. The array's load, the index and the access lie in one block, in that order,
// and the access is the only instruction that takes the index.
internal sealed record CountedElementAccess(
    int Access, int ArrayLoad, int CounterLoad, int IndexEnd, int Counter, int Offset, CliTypeIdentity Element);

// Reads each element access's operands back through the values they take (StackValueOrigins): the array, a local's or an
// argument's, loaded in the access's block, whose declared type gives the element type (ISlotArrayElementTypeReader);
// the index, a counter plus a constant (ICountedIndexReader), of an int local.
internal sealed class CountedElementAccessFinder(ICountedIndexReader indexes, ISlotArrayElementTypeReader elements)
    : ICountedElementAccessFinder
{
    private readonly ICountedIndexReader _indexes = indexes ?? throw new ArgumentNullException(nameof(indexes));
    private readonly ISlotArrayElementTypeReader _elements = elements ?? throw new ArgumentNullException(nameof(elements));

    public ImmutableArray<CountedElementAccess> Find(ValidatedControlFlowGraph controlFlow, StackValueOrigins values)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentNullException.ThrowIfNull(values);
        var graph = controlFlow.Graph;
        var body = graph.MethodBody;
        var instructions = body.Instructions;
        var indices = new Dictionary<int, int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++) indices[instructions[index].Offset] = index;
        var blockOf = new int[instructions.Length];
        foreach (var block in graph.Blocks) Array.Fill(blockOf, block.Index, indices[block.StartOffset], block.Instructions.Length);
        var found = ImmutableArray.CreateBuilder<CountedElementAccess>();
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
                _elements.Read(body, instructions[arrayLoad]) is not { } element ||
                values.SoleProducer(access, stack.Length - consumed + 1) is not { } indexEnd ||
                _indexes.Read(instructions, values, controlFlow, indexEnd) is not (var counterLoad, var counter, var offset) ||
                !(arrayLoad < counterLoad && counterLoad <= indexEnd && indexEnd < access) ||
                blockOf[arrayLoad] != blockOf[access] || blockOf[counterLoad] != blockOf[access] ||
                body.Locals[counter] != CliValueKind.I4)
            {
                continue;
            }
            found.Add(new CountedElementAccess(access, arrayLoad, counterLoad, indexEnd, counter, offset, element));
        }
        return found.ToImmutable();
    }
}
