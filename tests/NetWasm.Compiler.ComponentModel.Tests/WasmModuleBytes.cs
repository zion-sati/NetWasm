// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;

namespace NetWasm.Compiler.ComponentModel.Tests;

// Hand-built core module bytes, for tests that compare a tool's output with the exact module it should write.
internal static class WasmModuleBytes
{
    public static byte[] Module(params byte[][] sections) =>
        [0x00, 0x61, 0x73, 0x6d, 0x01, 0x00, 0x00, 0x00, .. sections.SelectMany(section => section)];

    public static byte[] Section(byte id, byte[] payload) => [id, .. U((uint)payload.Length), .. payload];

    public static byte[] Custom(string name, byte[] payload) => Section(0, [.. Name(name), .. payload]);

    // A name section's function name subsection.
    public static byte[] FunctionNames(params (uint Function, string Name)[] names) =>
        Subsection(1, Vec([.. names.Select(entry => (byte[])[.. U(entry.Function), .. Name(entry.Name)])]));

    public static byte[] Subsection(byte id, byte[] payload) => [id, .. U((uint)payload.Length), .. payload];

    public static byte[] Vec(params byte[][] items) => [.. U((uint)items.Length), .. items.SelectMany(item => item)];

    public static byte[] Bytes(ReadOnlySpan<byte> bytes) => [.. U((uint)bytes.Length), .. bytes];

    public static byte[] Name(string name) => Bytes(Encoding.UTF8.GetBytes(name));

    public static byte[] FuncType(byte[] parameters, byte[] results) =>
        [0x60, .. U((uint)parameters.Length), .. parameters, .. U((uint)results.Length), .. results];

    public static byte[] ImportFunction(string module, string name, uint type) => [.. Name(module), .. Name(name), 0, .. U(type)];

    public static byte[] ImportMemory(string module, string name, uint minimum) => [.. Name(module), .. Name(name), 2, 0x00, .. U(minimum)];

    public static byte[] Export(string name, byte kind, uint index) => [.. Name(name), kind, .. U(index)];

    // A memory's or table's limits with a minimum only.
    public static byte[] Limits(uint minimum) => [0x00, .. U(minimum)];

    // A funcref table's type with a minimum only.
    public static byte[] FuncrefTable(uint minimum) => [0x70, .. Limits(minimum)];

    // An immutable i32 global set to a constant.
    public static byte[] I32Global(int value) => [0x7f, 0x00, 0x41, .. S((uint)value), 0x0b];

    // A function body: its locals vector (none when empty), its instructions and its end.
    public static byte[] Body(byte[] locals, params byte[][] instructions)
    {
        byte[] content = [.. locals.Length == 0 ? new byte[] { 0 } : locals,
            .. instructions.SelectMany(instruction => instruction), 0x0b];
        return [.. U((uint)content.Length), .. content];
    }

    public static byte[] U(uint value)
    {
        var bytes = new List<byte>();
        do
        {
            var next = (byte)(value & 0x7f);
            value >>= 7;
            bytes.Add(value == 0 ? next : (byte)(next | 0x80));
        }
        while (value != 0);
        return [.. bytes];
    }

    // A non-negative value as a signed LEB128.
    public static byte[] S(uint value)
    {
        var bytes = new List<byte>();
        while (value >= 0x40)
        {
            bytes.Add((byte)(value & 0x7f | 0x80));
            value >>= 7;
        }
        bytes.Add((byte)value);
        return [.. bytes];
    }
}
