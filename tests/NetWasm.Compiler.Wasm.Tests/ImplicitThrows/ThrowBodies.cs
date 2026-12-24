// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Tests.ImplicitThrows;

// Function bodies written instruction by instruction, whose managed.throw is the module's third function.
internal static class ThrowBodies
{
    public const int Throw = 2;

    // A failed check's throw of the tag's kind.
    public static byte[] Tail(int tag) => [0x04, 0x40, 0x41, (byte)tag, 0x10, Throw, 0x00, 0x0B];

    public static byte[] Get(int local) => [0x20, (byte)local];

    public static byte[] Const(int value) => value is >= 0 and < 64
        ? [0x41, (byte)value]
        : [0x41, (byte)(value & 0x7F | 0x80), (byte)(value >> 7)];

    // A body with no locals: its code, then its end.
    public static byte[] Body(params byte[][] code) => [0x00, .. code.SelectMany(static part => part), 0x0B];
}
