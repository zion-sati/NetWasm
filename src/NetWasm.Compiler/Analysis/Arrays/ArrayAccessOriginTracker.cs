// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IArrayAccessOriginTracker
{
    // Moves the origins of the stack's values past the instruction: what it pushes, where each pushed value came from
    // when that is a slot, a slot plus a constant, a constant or a row; a loop version's mark keeps its first argument's
    // (VersionMarkReader); anything else it does not follow ends what the tracked stack can say.
    void Track(CilInstruction instruction, List<ArrayAccessOrigin> origins);
}

internal sealed class ArrayAccessOriginTracker(IRectangularRankFinder ranks, IVersionMarkReader marks) : IArrayAccessOriginTracker
{
    private readonly IRectangularRankFinder _ranks = ranks ?? throw new ArgumentNullException(nameof(ranks));
    private readonly IVersionMarkReader _marks = marks ?? throw new ArgumentNullException(nameof(marks));

    public void Track(CilInstruction instruction, List<ArrayAccessOrigin> origins)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(origins);
        switch (instruction.Operation)
        {
            case CilOperation.LoadLocal or CilOperation.LoadArgument:
                origins.Add(new(NamedSlot(instruction, CilOperation.LoadArgument), 0, false));
                return;
            case CilOperation.StoreLocal or CilOperation.StoreArgument:
                Consume(origins, 1, false);
                var stored = NamedSlot(instruction, CilOperation.StoreArgument);
                // A value already on the stack still holds the old one.
                for (var i = 0; i < origins.Count; i++)
                    if (Nullable.Equals(origins[i].Slot, stored) || origins[i].Of is { } row && row.Mentions(stored))
                        origins[i] = ArrayAccessOrigin.Unknown;
                return;
            case CilOperation.LoadInt32 when instruction.Operand is CilOperand.ConstantI4 constant:
                origins.Add(new(null, constant.Value, true));
                return;
            case CilOperation.Add or CilOperation.Subtract when origins.Count >= 2 &&
                origins[^2] is { Slot: not null } left && origins[^1] is { Constant: true } right:
                origins.RemoveRange(origins.Count - 2, 2);
                var sum = instruction.Operation == CilOperation.Add
                    ? (long)left.Offset + right.Offset
                    : (long)left.Offset - right.Offset;
                origins.Add(sum is >= int.MinValue and <= int.MaxValue ? left with { Offset = (int)sum } : ArrayAccessOrigin.Unknown);
                return;
            case CilOperation.Duplicate:
                origins.Add(origins[^1]);
                return;
            case CilOperation.Nop or CilOperation.Readonly or CilOperation.Volatile or CilOperation.Unaligned:
                return;
            // A reference read from an array slot at a known index.
            case CilOperation.LoadArrayElementReference or CilOperation.LoadArrayElement when origins.Count >= 2 &&
                (instruction.Operation == CilOperation.LoadArrayElementReference ||
                    instruction.Operand is CilOperand.TypeIdentity { Value.StackKind: CliValueKind.ManagedReference }) &&
                origins[^2] is { Slot: { } rows, Offset: 0, Constant: false, Of: null } && origins[^1] is { Known: true } at:
                origins.RemoveRange(origins.Count - 2, 2);
                origins.Add(ArrayAccessOrigin.Unknown with { Of = new ArrayRow(rows, at.Slot, at.Offset, at.Constant) });
                return;
            case CilOperation.Negate or CilOperation.OnesComplement:
                Consume(origins, 1, true);
                return;
            case CilOperation.LoadArrayElement or CilOperation.LoadArrayElementReference or
                CilOperation.LoadArrayElementAddress:
            case >= CilOperation.Add and <= CilOperation.RemainderUnsigned:
            case >= CilOperation.CompareEqual and <= CilOperation.CompareLessThanUnsigned:
                Consume(origins, 2, true);
                return;
            case CilOperation.StoreArrayElement or CilOperation.StoreArrayElementReference:
                Consume(origins, 3, false);
                return;
            case CilOperation.LoadRectangularArrayElement or CilOperation.LoadRectangularArrayElementAddress
                when _ranks.Find(instruction) is { } loadedRank:
                Consume(origins, loadedRank + 1, true);
                return;
            case CilOperation.StoreRectangularArrayElement when _ranks.Find(instruction) is { } storedRank:
                Consume(origins, storedRank + 2, false);
                return;
            case CilOperation.LoadArrayLength or CilOperation.LoadField or CilOperation.LoadFieldAddress or
                CilOperation.LoadObject:
            case >= CilOperation.ConvertInt32 and <= CilOperation.ConvertNumeric:
                Consume(origins, 1, true);
                return;
            case CilOperation.Pop or CilOperation.StoreStaticField:
                Consume(origins, 1, false);
                return;
            case CilOperation.StoreField or CilOperation.StoreObject:
                Consume(origins, 2, false);
                return;
            case >= CilOperation.LoadInt32 and <= CilOperation.LoadFieldToken:
            case CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress or CilOperation.LoadStaticField or
                CilOperation.LoadStaticFieldAddress or CilOperation.SizeOf:
                origins.Add(ArrayAccessOrigin.Unknown);
                return;
            case CilOperation.Call when _marks.Read(instruction) is > 0 and var arguments && origins.Count >= arguments:
                var first = origins[^arguments];
                origins.RemoveRange(origins.Count - arguments, arguments);
                origins.Add(first);
                return;
            default:
                // A call or branch ends what the tracked stack can say.
                origins.Clear();
                return;
        }
    }

    // The slot a load or store names, an argument for the given operation.
    private static Slot NamedSlot(CilInstruction instruction, CilOperation argument) =>
        (instruction.Operation == argument, ((CilOperand.Index)instruction.Operand).Value);

    private static void Consume(List<ArrayAccessOrigin> origins, int count, bool produces)
    {
        origins.RemoveRange(origins.Count - count, count);
        if (produces) origins.Add(ArrayAccessOrigin.Unknown);
    }
}
