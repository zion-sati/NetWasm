// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.IdempotentLoops;

internal sealed class BlockWriteEffectReader(IBlockWriteOperandReader operands, IAddressedLocalTracer addresses) : IBlockWriteEffectReader
{
    private readonly IBlockWriteOperandReader _operands = operands ?? throw new ArgumentNullException(nameof(operands));
    private readonly IAddressedLocalTracer _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));

    public BlockWriteEffects? Read(StackSlotProducers producers, ConstantCountedLoop loop)
    {
        ArgumentNullException.ThrowIfNull(producers);
        var destinations = new HashSet<int>();
        var sources = new HashSet<int>();
        var taken = new HashSet<int>();
        var first = loop.Jump + 1;
        for (var index = first; index < loop.Increment; index++)
        {
            var instruction = producers.Body.Instructions[index];
            if (IsEffectFree(instruction)) continue;
            if (_operands.Read(instruction) is not { } write || !producers.Stacks.TryGetValue(instruction.Offset, out var stack) ||
                _addresses.Trace(producers, first, index, stack.Length - 3 + write.Destination) is not { } destination)
            {
                return null;
            }
            destinations.Add(destination.Local);
            taken.Add(destination.Address);
            if (write.Source is not { } position) continue;
            if (_addresses.Trace(producers, first, index, stack.Length - 3 + position) is not { } source) return null;
            sources.Add(source.Local);
            taken.Add(source.Address);
        }
        return new(destinations, sources, taken);
    }

    private static bool IsEffectFree(CilInstruction instruction) => instruction.Operation switch
    {
        CilOperation.Nop or CilOperation.LoadInt32 or CilOperation.LoadInt64 or CilOperation.LoadFloat32 or
            CilOperation.LoadFloat64 or CilOperation.LoadVector128 or CilOperation.LoadNull or CilOperation.LoadArgument or
            CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt or CilOperation.Add or
            CilOperation.Subtract or CilOperation.Multiply or CilOperation.BitwiseAnd or CilOperation.BitwiseOr or
            CilOperation.BitwiseXor or CilOperation.ShiftLeft or CilOperation.ShiftRightSigned or
            CilOperation.ShiftRightUnsigned or CilOperation.Negate or CilOperation.OnesComplement or
            CilOperation.Pop or CilOperation.Unaligned or CilOperation.LoadLocalAddress or
            CilOperation.LoadLocal or CilOperation.StoreLocal => true,
        CilOperation.ConvertNumeric => instruction.Operand is CilOperand.NumericConversion { Checked: false },
        _ => false,
    };
}
