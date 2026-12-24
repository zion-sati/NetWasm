// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Tests.CheckedAccesses;

// Every instruction that accesses memory, as the binary format encodes it: its bytes before the operand that names the
// memory, how many bytes it accesses, the value it stores (or, for a lane load, merges into) and the value it gives.
internal static class AccessBodies
{
    internal sealed record Instruction(string Name, byte[] Code, int Size, CliValueKind Value, CliValueKind Result, bool HasLane = false)
    {
        public override string ToString() => Name;
    }

    private const CliValueKind None = CliValueKind.Void;

    public static readonly Instruction[] All =
    [
        new("i32.load", [0x28], 4, None, CliValueKind.I4),
        new("i64.load", [0x29], 8, None, CliValueKind.I8),
        new("f32.load", [0x2A], 4, None, CliValueKind.F4),
        new("f64.load", [0x2B], 8, None, CliValueKind.F8),
        new("i32.load8_s", [0x2C], 1, None, CliValueKind.I4),
        new("i32.load8_u", [0x2D], 1, None, CliValueKind.I4),
        new("i32.load16_s", [0x2E], 2, None, CliValueKind.I4),
        new("i32.load16_u", [0x2F], 2, None, CliValueKind.I4),
        new("i64.load8_s", [0x30], 1, None, CliValueKind.I8),
        new("i64.load8_u", [0x31], 1, None, CliValueKind.I8),
        new("i64.load16_s", [0x32], 2, None, CliValueKind.I8),
        new("i64.load16_u", [0x33], 2, None, CliValueKind.I8),
        new("i64.load32_s", [0x34], 4, None, CliValueKind.I8),
        new("i64.load32_u", [0x35], 4, None, CliValueKind.I8),
        new("i32.store", [0x36], 4, CliValueKind.I4, None),
        new("i64.store", [0x37], 8, CliValueKind.I8, None),
        new("f32.store", [0x38], 4, CliValueKind.F4, None),
        new("f64.store", [0x39], 8, CliValueKind.F8, None),
        new("i32.store8", [0x3A], 1, CliValueKind.I4, None),
        new("i32.store16", [0x3B], 2, CliValueKind.I4, None),
        new("i64.store8", [0x3C], 1, CliValueKind.I8, None),
        new("i64.store16", [0x3D], 2, CliValueKind.I8, None),
        new("i64.store32", [0x3E], 4, CliValueKind.I8, None),
        new("v128.load", [0xFD, 0], 16, None, CliValueKind.V128),
        new("v128.load8x8_s", [0xFD, 1], 8, None, CliValueKind.V128),
        new("v128.load8x8_u", [0xFD, 2], 8, None, CliValueKind.V128),
        new("v128.load16x4_s", [0xFD, 3], 8, None, CliValueKind.V128),
        new("v128.load16x4_u", [0xFD, 4], 8, None, CliValueKind.V128),
        new("v128.load32x2_s", [0xFD, 5], 8, None, CliValueKind.V128),
        new("v128.load32x2_u", [0xFD, 6], 8, None, CliValueKind.V128),
        new("v128.load8_splat", [0xFD, 7], 1, None, CliValueKind.V128),
        new("v128.load16_splat", [0xFD, 8], 2, None, CliValueKind.V128),
        new("v128.load32_splat", [0xFD, 9], 4, None, CliValueKind.V128),
        new("v128.load64_splat", [0xFD, 10], 8, None, CliValueKind.V128),
        new("v128.store", [0xFD, 11], 16, CliValueKind.V128, None),
        new("v128.load8_lane", [0xFD, 84], 1, CliValueKind.V128, CliValueKind.V128, true),
        new("v128.load16_lane", [0xFD, 85], 2, CliValueKind.V128, CliValueKind.V128, true),
        new("v128.load32_lane", [0xFD, 86], 4, CliValueKind.V128, CliValueKind.V128, true),
        new("v128.load64_lane", [0xFD, 87], 8, CliValueKind.V128, CliValueKind.V128, true),
        new("v128.store8_lane", [0xFD, 88], 1, CliValueKind.V128, None, true),
        new("v128.store16_lane", [0xFD, 89], 2, CliValueKind.V128, None, true),
        new("v128.store32_lane", [0xFD, 90], 4, CliValueKind.V128, None, true),
        new("v128.store64_lane", [0xFD, 91], 8, CliValueKind.V128, None, true),
        new("v128.load32_zero", [0xFD, 92], 4, None, CliValueKind.V128),
        new("v128.load64_zero", [0xFD, 93], 8, None, CliValueKind.V128),
    ];

    public static readonly Instruction[] Stores = [.. All.Where(static instruction => instruction.Result == None)];

    // The instruction with alignment 1 and the offset, and its lane (1) where it has one.
    public static byte[] At(Instruction instruction, uint offset) =>
        [.. instruction.Code, 0, .. Unsigned(offset), .. instruction.HasLane ? [(byte)1] : Array.Empty<byte>()];

    // The whole-value store of a kind.
    public static Instruction StoreOf(CliValueKind kind) => Stores.First(store => store.Value == kind);

    public static byte[] Value(CliValueKind kind) => kind switch
    {
        CliValueKind.Void => [],
        CliValueKind.I4 => [0x41, .. Signed(0x1234_5678)],
        CliValueKind.I8 => [0x42, .. Signed(0x1234_5678_9ABC_DEF0)],
        CliValueKind.F4 => [0x43, 1, 2, 3, 4],
        CliValueKind.F8 => [0x44, 1, 2, 3, 4, 5, 6, 7, 8],
        CliValueKind.V128 => [0xFD, 12, .. Enumerable.Range(101, 16).Select(static value => (byte)value)],
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static byte[] Address(bool is64, long value) => [is64 ? (byte)0x42 : (byte)0x41, .. Signed(value)];

    public static byte[] Unsigned(uint value)
    {
        var bytes = new List<byte>();
        for (; value > 0x7F; value >>= 7) bytes.Add((byte)(value | 0x80));
        bytes.Add((byte)value);
        return [.. bytes];
    }

    public static byte[] Signed(long value)
    {
        var bytes = new List<byte>();
        for (; value is < -64 or > 63; value >>= 7) bytes.Add((byte)(value | 0x80));
        bytes.Add((byte)(value & 0x7F));
        return [.. bytes];
    }
}
