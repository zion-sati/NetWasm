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
// the address of, loaded inside the loop with no branch into or out of the access. A store's value is read back by
// IValueStartFinder and the index by ISequenceCounterIndexReader.
internal sealed class ArrayElementAccessFinder(
    IValueStartFinder values,
    ISequenceCounterIndexReader indexes,
    IRuntimeIntrinsicRegistry intrinsics) : IArrayElementAccessFinder
{
    private readonly IValueStartFinder _values = values ?? throw new ArgumentNullException(nameof(values));
    private readonly ISequenceCounterIndexReader _indexes = indexes ?? throw new ArgumentNullException(nameof(indexes));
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
        var sequence = new InstructionSequence(instructions);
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
            var indexEnd = sequence.Previous(operation, head);
            if (kind == ArrayElementAccessKind.Store)
            {
                if (_values.Find(instructions, indexEnd, head) is not { } valueStart) continue;
                indexEnd = sequence.Previous(valueStart, head);
            }
            // A versioned loop's copy marks the index (ldloc array; call InBoundsIndex.Of): the mark goes with the index.
            var markEnd = indexEnd;
            if (IsMark(instructions[indexEnd]))
            {
                indexEnd = sequence.Previous(sequence.Previous(indexEnd, head), head);
            }
            if (_indexes.Read(sequence, indexEnd, head, counter) is not var (indexStart, offset)) continue;
            var array = sequence.Previous(indexStart, head);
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
