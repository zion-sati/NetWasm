// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

internal enum ArrayElementAccessKind
{
    Load,
    Store,
    Address,
}

// A proven element access at a loop's counter plus Offset: Array loads the array, the local or argument Variable;
// IndexStart to IndexEnd compute the index, IndexEnd taking in a versioned loop's mark of it; Operation is the access,
// of an Element of 2, 4 or 8 bytes.
internal sealed record ArrayElementAccess(
    int Array,
    int IndexStart,
    int IndexEnd,
    int Operation,
    int Offset,
    ArrayElementAccessKind Kind,
    CliTypeIdentity Element,
    (bool Argument, int Index) Variable);

internal interface IArrayElementAccessFinder
{
    // The proven accesses in the loop from head to its backward branch at back, at counter plus a constant, of arrays
    // the loop does not write, in order.
    ImmutableArray<ArrayElementAccess> Find(
        CilMethodBody body,
        ArrayBoundsProof proof,
        MethodBranchLayout layout,
        int head,
        int back,
        int counter,
        IReadOnlySet<(bool Argument, int Index)> addressed);
}

// ldelem, stelem and ldelema of a primitive of 2, 4 or 8 bytes that the bounds proof covers, at `i`, `i + k` or
// `i - k` with a constant k, of an array a local or argument holds that the loop does not store and nothing takes
// the address of, loaded inside the loop with no branch into or out of the access.
internal sealed class ArrayElementAccessFinder(IStackEffectResolver stack, IRuntimeIntrinsicRegistry intrinsics) : IArrayElementAccessFinder
{
    private readonly IStackEffectResolver _stack = stack ?? throw new ArgumentNullException(nameof(stack));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public ImmutableArray<ArrayElementAccess> Find(
        CilMethodBody body,
        ArrayBoundsProof proof,
        MethodBranchLayout layout,
        int head,
        int back,
        int counter,
        IReadOnlySet<(bool Argument, int Index)> addressed)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(proof);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(addressed);
        var instructions = body.Instructions;
        var written = Enumerable.Range(head, back - head)
            .Where(index => instructions[index].Operation is CilOperation.StoreLocal or CilOperation.StoreArgument)
            .Select(index => (instructions[index].Operation == CilOperation.StoreArgument, ((CilOperand.Index)instructions[index].Operand).Value))
            .ToHashSet();
        var accesses = ImmutableArray.CreateBuilder<ArrayElementAccess>();
        for (var operation = head + 2; operation < back; operation++)
        {
            var instruction = instructions[operation];
            ArrayElementAccessKind? kind = instruction.Operation switch
            {
                CilOperation.LoadArrayElement => ArrayElementAccessKind.Load,
                CilOperation.StoreArrayElement => ArrayElementAccessKind.Store,
                CilOperation.LoadArrayElementAddress => ArrayElementAccessKind.Address,
                _ => null,
            };
            if (kind is null || !proof.AccessOffsets.Contains(instruction.Offset) ||
                instruction.Operand is not CilOperand.TypeIdentity { Value: var element } ||
                PrimitiveElements.Size(element) is not (2 or 4 or 8))
            {
                continue;
            }
            // A store's value comes after its index.
            var indexEnd = Previous(instructions, operation, head);
            if (kind == ArrayElementAccessKind.Store)
            {
                if (ValueStart(instructions, indexEnd, head) is not { } valueStart) continue;
                indexEnd = Previous(instructions, valueStart, head);
            }
            // A versioned loop's copy marks the index (ldloc array; call InBoundsIndex.Of): the mark goes with the index.
            var markEnd = indexEnd;
            if (IsMark(instructions[indexEnd]))
            {
                indexEnd = Previous(instructions, Previous(instructions, indexEnd, head), head);
            }
            if (Index(instructions, indexEnd, head, counter) is not var (indexStart, offset)) continue;
            var array = Previous(instructions, indexStart, head);
            if (array < head || Variable(instructions[array]) is not { } variable || written.Contains(variable) ||
                addressed.Contains(variable) ||
                Enumerable.Range(array + 1, operation - array).Any(next => layout.Sources.ContainsKey(next) ||
                    instructions[next].Operand is CilOperand.BranchTarget))
            {
                continue;
            }
            accesses.Add(new(array, indexStart, markEnd, operation, offset, kind.Value, element, variable));
        }
        return accesses.ToImmutable();
    }

    // The first instruction of the one value that ends at end, or null where the stack effects do not say.
    private int? ValueStart(ImmutableArray<CilInstruction> instructions, int end, int head)
    {
        var need = 1;
        for (var index = end; index >= head; index--)
        {
            if (instructions[index].Operation == CilOperation.Nop) continue;
            if (_stack.Resolve(instructions[index]) is not var (pops, pushes)) return null;
            need -= pushes;
            if (need < 0) return null;
            need += pops;
            if (need == 0) return index;
        }
        return null;
    }

    // The counter, or the counter plus or minus a constant k, ending at end: its first instruction and the offset;
    // null otherwise.
    private static (int Start, int Offset)? Index(ImmutableArray<CilInstruction> instructions, int end, int head, int counter)
    {
        if (end < head) return null;
        if (instructions[end] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } })
        {
            return local == counter ? (end, 0) : null;
        }
        if (instructions[end].Operation is not (CilOperation.Add or CilOperation.Subtract)) return null;
        var constant = Previous(instructions, end, head);
        var load = Previous(instructions, constant, head);
        return load >= head &&
            instructions[constant] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: > int.MinValue and var k } } &&
            instructions[load] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var read } } && read == counter
            ? (load, instructions[end].Operation == CilOperation.Add ? k : -k)
            : null;
    }

    // The instruction before index, past any nops, or one before first when there is none.
    private static int Previous(ImmutableArray<CilInstruction> instructions, int index, int first)
    {
        do index--;
        while (index >= first && instructions[index].Operation == CilOperation.Nop);
        return index;
    }

    private static (bool Argument, int Index)? Variable(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } => (false, local),
        { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } => (true, argument),
        _ => null,
    };

    private bool IsMark(CilInstruction instruction) =>
        instruction.Operation == CilOperation.Call &&
        _intrinsics.TryGetIntrinsic(CilOperands.MethodKey(instruction.Operand), out var intrinsic) &&
        intrinsic == RuntimeIntrinsic.InBoundsIndex;
}
