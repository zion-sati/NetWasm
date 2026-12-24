// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Emission.CheckedAccesses;

// Finds every instruction of a body that accesses memory. An access it cannot describe is refused, so that none goes
// unchecked: the atomic instructions, which the compiler does not write, and an access to a second memory.
internal sealed class MemoryAccessScanner : IMemoryAccessScanner
{
    private const byte RefFunc = 0xD2;
    private const byte Miscellaneous = 0xFC;
    private const byte Simd = 0xFD;
    private const byte Atomic = 0xFE;
    private const int AtomicFence = 3;
    private const uint NamesMemory = 0x40;

    public ImmutableArray<MemoryAccess> Scan(ReadOnlySpan<byte> body)
    {
        var accesses = ImmutableArray.CreateBuilder<MemoryAccess>();
        var operands = ImmutableArray.CreateBuilder<WasmIndexOperand>();
        var calls = 0;
        var position = WasmBodyReader.AtCode(body).Position;
        while (position < body.Length)
        {
            operands.Clear();
            var next = WasmInstructionDecoder.Next(body, position, operands);
            if (Read(body, position) is var (shape, offset)) accesses.Add(new(position, next, shape, offset, calls));
            foreach (var operand in operands)
            {
                if (operand.Space == WasmIndexSpace.Memory && operand.Index != 0)
                    throw WasmBodyReader.Unsupported("an access to a second memory", position);
                if (operand.Space == WasmIndexSpace.Function && body[operand.Offset - 1] != RefFunc) calls++;
            }
            position = next;
        }
        return accesses.ToImmutable();
    }

    private static (MemoryAccessShape Shape, ulong Offset)? Read(ReadOnlySpan<byte> body, int position)
    {
        var reader = new WasmBodyReader(body);
        reader.Seek(position);
        var opcode = reader.Byte();
        switch (opcode)
        {
            case >= 0x28 and <= 0x3E:
                return (Scalar(opcode), Offset(ref reader));
            case Miscellaneous:
                return Bulk(ref reader);
            case Simd:
                return Vector(ref reader);
            case Atomic when reader.Unsigned() != AtomicFence:
                throw WasmBodyReader.Unsupported("an atomic access", position);
            default:
                return null;
        }
    }

    private static MemoryAccessShape Scalar(byte opcode)
    {
        var value = opcode switch
        {
            0x28 or 0x2C or 0x2D or 0x2E or 0x2F or 0x36 or 0x3A or 0x3B => CliValueKind.I4,
            0x2A or 0x38 => CliValueKind.F4,
            0x2B or 0x39 => CliValueKind.F8,
            _ => CliValueKind.I8,
        };
        var size = opcode switch
        {
            0x2C or 0x2D or 0x30 or 0x31 or 0x3A or 0x3C => 1,
            0x2E or 0x2F or 0x32 or 0x33 or 0x3B or 0x3D => 2,
            0x28 or 0x2A or 0x34 or 0x35 or 0x36 or 0x38 or 0x3E => 4,
            _ => 8,
        };
        return opcode < 0x36
            ? new(opcode, MemoryAccessKind.Scalar, size, CliValueKind.Void, value)
            : new(opcode, MemoryAccessKind.Scalar, size, value, CliValueKind.Void);
    }

    private static (MemoryAccessShape Shape, ulong Offset)? Bulk(ref WasmBodyReader reader)
    {
        var number = reader.Unsigned();
        var opcode = Miscellaneous * 256 + (int)number;
        return number switch
        {
            8 => (new(opcode, MemoryAccessKind.Initialize, 0, CliValueKind.Void, CliValueKind.Void, Segment: (int)reader.Unsigned()), 0),
            10 => (new(opcode, MemoryAccessKind.Copy, 0, CliValueKind.Void, CliValueKind.Void), 0),
            11 => (new(opcode, MemoryAccessKind.Fill, 0, CliValueKind.I4, CliValueKind.Void), 0),
            _ => null,
        };
    }

    private static (MemoryAccessShape Shape, ulong Offset)? Vector(ref WasmBodyReader reader)
    {
        var number = reader.Unsigned();
        var size = number switch
        {
            0 or 11 => 16, // v128.load, v128.store
            >= 1 and <= 6 => 8, // the loads that extend each lane
            >= 7 and <= 10 => 1 << (int)(number - 7), // the splat loads
            >= 84 and <= 91 => 1 << (int)((number - 84) % 4), // the lane loads, then the lane stores
            92 => 4, // v128.load32_zero
            93 => 8, // v128.load64_zero
            _ => 0,
        };
        if (size == 0) return null;
        var offset = Offset(ref reader);
        return (new(
            Simd * 256 + (int)number,
            MemoryAccessKind.Scalar,
            size,
            number is 11 or >= 84 and <= 91 ? CliValueKind.V128 : CliValueKind.Void,
            number is 11 or >= 88 and <= 91 ? CliValueKind.Void : CliValueKind.V128,
            number is >= 84 and <= 91 ? reader.Byte() : -1), offset);
    }

    private static ulong Offset(ref WasmBodyReader reader)
    {
        if ((reader.Unsigned() & NamesMemory) != 0) reader.Unsigned();
        return reader.Unsigned64();
    }
}
