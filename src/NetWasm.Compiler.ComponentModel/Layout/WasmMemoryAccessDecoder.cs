// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

internal static class WasmMemoryAccessDecoder
{
    private const byte I32 = 0x7F;
    private const byte I64 = 0x7E;
    private const byte F32 = 0x7D;
    private const byte F64 = 0x7C;
    private const uint NamesMemory = 0x40;

    // The width and value type of each load from 0x28 and store from 0x36, in opcode order.
    private static readonly (int Width, byte Type, bool Whole)[] Loads =
    [
        (4, I32, true), (8, I64, true), (4, F32, true), (8, F64, true),
        (1, I32, false), (1, I32, false), (2, I32, false), (2, I32, false),
        (1, I64, false), (1, I64, false), (2, I64, false), (2, I64, false), (4, I64, false), (4, I64, false),
    ];

    private static readonly (int Width, byte Type, bool Whole)[] Writes =
    [
        (4, I32, true), (8, I64, true), (4, F32, true), (8, F64, true),
        (1, I32, false), (2, I32, false), (1, I64, false), (2, I64, false), (4, I64, false),
    ];

    // The scalar loads, then the scalar stores.
    public const byte FirstLoad = 0x28;
    private const byte FirstStore = 0x36;
    public const byte LastStore = 0x3E;

    // The access of the instruction, or null when it is another instruction or names a memory by its index.
    public static WasmMemoryAccess? Decode(byte[] coreModule, WasmBodyInstruction instruction)
    {
        var opcode = instruction.Opcode;
        if (opcode is < FirstLoad or > LastStore) return null;
        var at = instruction.Offset + 1;
        if ((WasmMergeRead.Unsigned(coreModule, ref at) & NamesMemory) != 0) return null;
        var stores = opcode >= FirstStore;
        var (width, type, whole) = stores ? Writes[opcode - FirstStore] : Loads[opcode - FirstLoad];
        return new(opcode, width, stores, whole, type, StaticOffsetAt(coreModule, at));
    }

    private static ulong StaticOffsetAt(byte[] coreModule, int at)
    {
        ulong value = 0;
        var shift = 0;
        byte next;
        do
        {
            next = WasmMergeRead.Byte(coreModule, ref at);
            value |= (ulong)(next & 0x7F) << shift;
            shift += 7;
        }
        while ((next & 0x80) != 0);
        return value;
    }
}
