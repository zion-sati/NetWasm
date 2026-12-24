// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;

namespace NetWasm.Compiler.Wasm.Outlining;

// The bytes an outlined body's code is written in.
internal static class WasmOutlineCode
{
    public static void Instruction(ArrayBufferWriter<byte> output, byte opcode, uint immediate)
    {
        output.Write([opcode]);
        Unsigned(output, immediate);
    }

    public static uint ReadUnsigned(byte[] bytes, ref int position)
    {
        uint value = 0;
        var shift = 0;
        byte current;
        do
        {
            current = bytes[position++];
            value |= (uint)(current & 0x7F) << shift;
            shift += 7;
        }
        while ((current & 0x80) != 0);
        return value;
    }

    public static void Unsigned(ArrayBufferWriter<byte> output, uint value)
    {
        do
        {
            var current = (byte)(value & 0x7F);
            value >>= 7;
            if (value != 0) current |= 0x80;
            output.Write([current]);
        }
        while (value != 0);
    }

    // The signed LEB128 of a way's number, which is never negative.
    public static void Signed(ArrayBufferWriter<byte> output, uint value)
    {
        while (true)
        {
            var current = (byte)(value & 0x7F);
            value >>= 7;
            var done = value == 0 && (current & 0x40) == 0;
            if (!done) current |= 0x80;
            output.Write([current]);
            if (done) return;
        }
    }
}
