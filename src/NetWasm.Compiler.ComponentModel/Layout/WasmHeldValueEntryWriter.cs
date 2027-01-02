// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

/// <summary>
/// The guard compares without wrapping: with 32-bit addresses in 64-bit integers, where the base, the static offset and
/// the width cannot overflow, and with 64-bit addresses by what the memory's size leaves after the offset and the width.
/// </summary>
public sealed class WasmHeldValueEntryWriter : IWasmHeldValueEntryWriter
{
    private const byte If = 0x04;
    private const byte Else = 0x05;
    private const byte End = 0x0B;
    private const byte LocalGet = 0x20;
    private const byte LocalSet = 0x21;
    private const byte LocalTee = 0x22;
    private const byte MemorySize = 0x3F;
    private const byte I32Const = 0x41;
    private const byte I64Const = 0x42;
    private const byte F32Const = 0x43;
    private const byte F64Const = 0x44;
    private const byte I64LessOrEqualUnsigned = 0x58;
    private const byte I64GreaterOrEqualUnsigned = 0x5A;
    private const byte I32And = 0x71;
    private const byte I64Add = 0x7C;
    private const byte I64Subtract = 0x7D;
    private const byte I64ShiftLeft = 0x86;
    private const byte I64ExtendI32Unsigned = 0xAD;
    private const byte I32 = 0x7F;
    private const byte I64 = 0x7E;
    private const byte F32 = 0x7D;
    private const byte BytesPerPageShift = 16;

    public byte[] Write(WasmHeldValueEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var code = new WasmMergeSink();
        code.Write(entry.Base);
        if (entry.Guard == WasmHeldValueGuard.None) code.Write(entry.Load);
        else Guard(code, entry);
        Local(code, LocalSet, entry.Value);
        return code.ToArray();
    }

    private static void Guard(WasmMergeSink code, WasmHeldValueEntry entry)
    {
        Local(code, LocalTee, entry.Address);
        var past = entry.Access.StaticOffset + (ulong)entry.Access.Width;
        if (entry.Guard == WasmHeldValueGuard.Memory64) Fits64(code, past);
        else Fits32(code, past);
        code.Byte(If);
        code.Byte(entry.Access.Type);
        Local(code, LocalGet, entry.Address);
        code.Write(entry.Load);
        code.Byte(Else);
        Zero(code, entry.Access.Type);
        code.Byte(End);
    }

    // The base on the stack, extended, plus past <= memory.size, extended, << 16.
    private static void Fits32(WasmMergeSink code, ulong past)
    {
        code.Byte(I64ExtendI32Unsigned);
        Constant(code, past);
        code.Byte(I64Add);
        Size(code);
        code.Byte(I64ExtendI32Unsigned);
        Constant(code, BytesPerPageShift);
        code.Byte(I64ShiftLeft);
        code.Byte(I64LessOrEqualUnsigned);
    }

    // The base on the stack <= size - past, and size >= past.
    private static void Fits64(WasmMergeSink code, ulong past)
    {
        Bytes(code);
        Constant(code, past);
        code.Byte(I64Subtract);
        code.Byte(I64LessOrEqualUnsigned);
        Bytes(code);
        Constant(code, past);
        code.Byte(I64GreaterOrEqualUnsigned);
        code.Byte(I32And);

        static void Bytes(WasmMergeSink code)
        {
            Size(code);
            Constant(code, BytesPerPageShift);
            code.Byte(I64ShiftLeft);
        }
    }

    private static void Size(WasmMergeSink code)
    {
        code.Byte(MemorySize);
        code.Byte(0);
    }

    private static void Local(WasmMergeSink code, byte opcode, uint local)
    {
        code.Byte(opcode);
        code.Unsigned(local);
    }

    // An i64.const of a value below 2^63.
    private static void Constant(WasmMergeSink code, ulong value)
    {
        code.Byte(I64Const);
        for (; value >= 0x40; value >>= 7) code.Byte((byte)(value & 0x7F | 0x80));
        code.Byte((byte)value);
    }

    private static void Zero(WasmMergeSink code, byte type)
    {
        var (opcode, bytes) = type switch
        {
            I32 => (I32Const, 1),
            I64 => (I64Const, 1),
            F32 => (F32Const, 4),
            _ => (F64Const, 8),
        };
        code.Byte(opcode);
        for (var index = 0; index < bytes; index++) code.Byte(0);
    }
}
