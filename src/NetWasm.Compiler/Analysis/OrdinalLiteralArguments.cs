// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// What stands for a literal of at most 16 chars in a call to the core library's unrolled ordinal comparisons (String's
// and MemoryExtensions' OrdinalLiteral0 to OrdinalLiteral16): the kind of comparison, then for a literal that has chars
// its length and its first and last chunks of 2, 4, 8 or 16 bytes, the widest the literal fills, little-endian UTF-16.
// The two chunks overlap where the literal is shorter than two of them.
internal static class OrdinalLiteralArguments
{
    // The longest literal the comparisons take, as .NET's JIT unrolls up to 16 chars where vectors are 16 bytes.
    internal const int MaximumLength = 16;

    internal static List<CilInstruction> Of(CilInstruction origin, int comparison, string literal)
    {
        List<CilInstruction> arguments = [Int32(origin, comparison)];
        if (literal.Length == 0)
        {
            return arguments;
        }
        var bytes = new byte[literal.Length * sizeof(char)];
        for (var index = 0; index < literal.Length; index++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(index * sizeof(char)), literal[index]);
        }
        var width = ChunkBytes(literal.Length);
        arguments.Add(Int32(origin, literal.Length));
        arguments.Add(Chunk(origin, bytes.AsSpan(0, width)));
        arguments.Add(Chunk(origin, bytes.AsSpan(bytes.Length - width)));
        return arguments;
    }

    // The widest chunk a literal of the length fills: 2, 4, 8 or 16 bytes, and none for the empty literal.
    internal static int ChunkBytes(int length) => (length * sizeof(char)) switch
    {
        0 => 0,
        >= 16 => 16,
        >= 8 => 8,
        >= 4 => 4,
        _ => 2,
    };

    internal static CilInstruction Int32(CilInstruction origin, int value) =>
        origin with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(value) };

    private static CilInstruction Chunk(CilInstruction origin, ReadOnlySpan<byte> chunk) => chunk.Length switch
    {
        2 => Int32(origin, BinaryPrimitives.ReadUInt16LittleEndian(chunk)),
        4 => Int32(origin, BinaryPrimitives.ReadInt32LittleEndian(chunk)),
        8 => origin with
        {
            Operation = CilOperation.LoadInt64,
            Operand = new CilOperand.ConstantI8(BinaryPrimitives.ReadInt64LittleEndian(chunk)),
        },
        _ => origin with
        {
            Operation = CilOperation.LoadVector128,
            Operand = new CilOperand.VectorBytes(BinaryPrimitives.ReadInt64LittleEndian(chunk),
                BinaryPrimitives.ReadInt64LittleEndian(chunk[8..])),
        },
    };
}
