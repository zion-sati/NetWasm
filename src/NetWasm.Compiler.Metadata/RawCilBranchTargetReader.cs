// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Reflection.Emit;

namespace NetWasm.Compiler.Metadata;

// The offsets a branch or switch operand names: signed displacements from the end of the instruction.
internal sealed class RawCilBranchTargetReader : IRawCilBranchTargetReader
{
    public ImmutableArray<int> Read(OpCode code, ReadOnlySpan<byte> bytes, int position, int size)
    {
        var next = position + size;
        if (code.OperandType == OperandType.ShortInlineBrTarget)
            return [Target(next, unchecked((sbyte)bytes[position]))];
        if (code.OperandType == OperandType.InlineBrTarget)
            return [Target(next, BinaryPrimitives.ReadInt32LittleEndian(bytes[position..]))];
        if (code.OperandType != OperandType.InlineSwitch) return [];
        var count = BinaryPrimitives.ReadInt32LittleEndian(bytes[position..]);
        var targets = ImmutableArray.CreateBuilder<int>(count);
        for (var index = 0; index < count; index++)
            targets.Add(Target(next, BinaryPrimitives.ReadInt32LittleEndian(bytes[(position + 4 + index * 4)..])));
        return targets.MoveToImmutable();
    }

    private static int Target(int next, int displacement)
    {
        var target = (long)next + displacement;
        if (target < 0 || target > int.MaxValue)
            throw new BadImageFormatException("Invalid CLI branch target while proving a readonly field.");
        return (int)target;
    }
}
