// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Forwarding;

// A method without exception regions cannot observe a constructor that stops partway, and nothing between the
// construction and the store touches the local or runs code that could reach it through an address. The constructor itself
// could, as `value = new T(ref value)` does, and would read what it has written so far where the old value should still be,
// so a local something may reach by its address is no destination.
internal sealed class ConstructionDestinationFinder : IConstructionDestinationFinder
{
    // Instructions that neither reach a local through an address nor run other code.
    private static readonly FrozenSet<CilOperation> PlainOperations = new[]
    {
        CilOperation.Nop, CilOperation.LoadLocal, CilOperation.StoreLocal, CilOperation.LoadArgument,
        CilOperation.LoadInt32, CilOperation.LoadInt64, CilOperation.LoadFloat32, CilOperation.LoadFloat64, CilOperation.LoadVector128,
        CilOperation.LoadNull, CilOperation.Duplicate, CilOperation.Pop,
        CilOperation.Add, CilOperation.Subtract, CilOperation.Multiply,
        CilOperation.BitwiseAnd, CilOperation.BitwiseOr, CilOperation.BitwiseXor,
        CilOperation.ShiftLeft, CilOperation.ShiftRightSigned, CilOperation.ShiftRightUnsigned,
        CilOperation.Negate, CilOperation.OnesComplement, CilOperation.Select, CilOperation.ShuffleConstant,
        CilOperation.ShufflePairConstant,
    }.ToFrozenSet();

    public int? Find(InliningCaller caller, int construction, CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(type);
        var producers = caller.Producers;
        var body = producers.Body;
        if (!body.ExceptionRegions.IsEmpty)
        {
            return null;
        }
        for (var index = construction + 1; index < body.Instructions.Length && !producers.Enters(index); index++)
        {
            var instruction = body.Instructions[index];
            if (instruction is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index stored } &&
                producers.FindTop(index) == construction)
            {
                return body.LocalSignatureTypes[stored.Value].Equals(type) &&
                    !body.Instructions[(construction + 1)..index].Any(between =>
                        between.Operand is CilOperand.Index { Value: var local } && local == stored.Value &&
                        between.Operation is CilOperation.LoadLocal or CilOperation.LoadLocalAddress or CilOperation.StoreLocal) &&
                    !caller.HeldLocals.Value.Contains(stored.Value)
                    ? index
                    : null;
            }
            if (!PlainOperations.Contains(instruction.Operation))
            {
                return null;
            }
        }
        return null;
    }
}
