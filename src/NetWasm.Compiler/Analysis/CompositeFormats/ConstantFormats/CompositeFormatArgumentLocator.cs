// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;

internal sealed class CompositeFormatArgumentLocator : ICompositeFormatArgumentLocator
{
    // The most elements of a params array TypedCompositeFormat.Format takes.
    private const int MaximumArguments = 8;

    public CompositeFormatSources? Locate(CompositeFormatScan scan, int index, CompositeFormatCall call)
    {
        var instruction = scan.Body.Instructions[index];
        if (!scan.Validated.InstructionEntryStacks.TryGetValue(instruction.Offset, out var stack))
        {
            return null;
        }
        if (call.Params)
        {
            var removed = new List<int>();
            return stack.Length >= 2 && ArrayElements(scan, index, stack.Length - 1, removed) is { } elements
                ? new(stack.Length - 2, elements, [.. removed])
                : null;
        }
        if (stack.Length < call.Arguments + 1)
        {
            return null;
        }
        var formatSlot = stack.Length - call.Arguments - 1;
        return new(formatSlot, [.. Enumerable.Range(0, call.Arguments).Select(argument =>
            new CompositeFormatSource(instruction.Offset, formatSlot + 1 + argument, index))], []);
    }

    // The elements of the object array a params call is passed, as C# builds it: a length, newarr object, then for each
    // element in order dup, its index, its value and stelem.ref, the last dup's array being the call's argument. Each
    // value is read where it is stored. The array and its copies are read only there, so without the length, newarr,
    // dups, indices and stores each value stays on the stack in order for the call. Null for any other array, or more
    // elements than TypedCompositeFormat takes.
    private static ImmutableArray<CompositeFormatSource>? ArrayElements(
        CompositeFormatScan scan, int call, int arraySlot, List<int> removed)
    {
        var (body, validated, producers) = scan;
        var instructions = body.Instructions;
        var dups = new List<int>();
        var current = producers.Producer(instructions[call].Offset, arraySlot);
        while (current is { } dup && instructions[dup].Operation == CilOperation.Duplicate)
        {
            dups.Add(dup);
            current = producers.Producer(instructions[dup].Offset, Top(dup));
        }
        dups.Reverse();
        if (current is not { } array ||
            instructions[array] is not
            {
                Operation: CilOperation.NewArray,
                Operand: CilOperand.TypeIdentity { Value.CanonicalName: "primitive:object" },
            } ||
            producers.Producer(instructions[array].Offset, Top(array)) is not { } length ||
            instructions[length] is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var count } } ||
            count != dups.Count || count is < 1 or > MaximumArguments ||
            !producers.ReadersOf(length).SetEquals([array]) ||
            !producers.ReadersOf(array).SetEquals([dups[0]]))
        {
            return null;
        }
        var elements = new CompositeFormatSource[count];
        for (var element = 0; element < count; element++)
        {
            var next = element + 1 < count ? dups[element + 1] : call;
            var readers = producers.ReadersOf(dups[element]);
            // The next dup or the call reads each copy, as the producers above were followed; so does its store.
            if (readers.Count != 2)
            {
                return null;
            }
            var store = readers.First(reader => reader != next);
            var position = dups[element] + 1;
            if (instructions[store].Operation != CilOperation.StoreArrayElementReference ||
                store < position || store > next ||
                instructions[position] is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var stored } } ||
                stored != element ||
                !producers.ReadersOf(position).SetEquals([store]))
            {
                return null;
            }
            elements[element] = new(instructions[store].Offset, Top(store), store);
            removed.AddRange([dups[element], position, store]);
        }
        removed.AddRange([length, array]);
        return [.. elements];

        int Top(int instruction) => validated.InstructionEntryStacks[instructions[instruction].Offset].Length - 1;
    }
}
