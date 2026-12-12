// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Tests.Layout;

// A function of a test module: its type, its locals as declared (groups of count and type), and its instructions
// without the final end.
internal sealed record LoopLayoutFunction(uint Type, byte[] Locals, byte[] Code);

// Builds core modules for the loop layout tests: the given function types, one function for each body, and custom
// sections after the code, each a name and its contents.
internal static class LoopLayoutModules
{
    public const byte I32 = 0x7F;
    public const byte I64 = 0x7E;
    public const byte Unreachable = 0x00;
    public const byte Nop = 0x01;
    public const byte Block = 0x02;
    public const byte Loop = 0x03;
    public const byte If = 0x04;
    public const byte Else = 0x05;
    public const byte End = 0x0B;
    public const byte Br = 0x0C;
    public const byte BrIf = 0x0D;
    public const byte BrTable = 0x0E;
    public const byte Return = 0x0F;
    public const byte Call = 0x10;
    public const byte CallIndirect = 0x11;
    public const byte DelegateOp = 0x18;
    public const byte Drop = 0x1A;
    public const byte TryTable = 0x1F;
    public const byte LocalGet = 0x20;
    public const byte LocalSet = 0x21;
    public const byte LocalTee = 0x22;
    public const byte I32Const = 0x41;
    public const byte I64Const = 0x42;
    public const byte I32Eqz = 0x45;
    public const byte I32LtS = 0x48;
    public const byte I32Add = 0x6A;
    public const byte I32Sub = 0x6B;
    public const byte RefNull = 0xD0;
    public const byte BrOnNull = 0xD5;
    public const byte FuncRef = 0x70;
    public const byte Catch = 0x00;
    public const byte CatchAll = 0x02;
    public const byte Empty = 0x40;

    public static byte[] Module(
        (byte[] Parameters, byte[] Results)[] types,
        LoopLayoutFunction[] functions,
        params (string Name, byte[] Contents)[] customSections)
    {
        var module = new List<byte> { 0x00, 0x61, 0x73, 0x6d, 0x01, 0x00, 0x00, 0x00 };
        var typeSection = new List<byte>(Unsigned((uint)types.Length));
        foreach (var (parameters, results) in types)
        {
            typeSection.Add(0x60);
            typeSection.AddRange([.. Unsigned((uint)parameters.Length), .. parameters]);
            typeSection.AddRange([.. Unsigned((uint)results.Length), .. results]);
        }
        Section(module, 1, [.. typeSection]);
        Section(module, 3,
            [.. Unsigned((uint)functions.Length), .. functions.SelectMany(function => Unsigned(function.Type))]);
        var code = new List<byte>(Unsigned((uint)functions.Length));
        foreach (var function in functions)
        {
            byte[] body = [.. function.Locals, .. function.Code, End];
            code.AddRange(Unsigned((uint)body.Length));
            code.AddRange(body);
        }
        Section(module, 10, [.. code]);
        foreach (var (name, contents) in customSections) Section(module, 0, [.. Name(name), .. contents]);
        return [.. module];
    }

    // The bodies of a module Module wrote, each its locals and instructions with the final end.
    public static List<byte[]> Bodies(byte[] module)
    {
        var at = 8;
        while (at < module.Length)
        {
            var id = module[at++];
            var size = (int)Read(module, ref at);
            if (id != 10)
            {
                at += size;
                continue;
            }
            var bodies = new List<byte[]>();
            for (var count = Read(module, ref at); count > 0; count--)
            {
                var length = (int)Read(module, ref at);
                bodies.Add(module[at..(at + length)]);
                at += length;
            }
            return bodies;
        }
        throw new InvalidOperationException("the module has no code section");
    }

    public static byte[] Code(params byte[][] parts) => [.. parts.SelectMany(part => part)];

    public static byte[] Op(params byte[] bytes) => bytes;

    public static byte[] Get(uint local) => [LocalGet, .. Unsigned(local)];

    public static byte[] Set(uint local) => [LocalSet, .. Unsigned(local)];

    public static byte[] Tee(uint local) => [LocalTee, .. Unsigned(local)];

    public static byte[] Const(int value) => [I32Const, .. Signed(value)];

    public static byte[] Name(string name) =>
        [.. Unsigned((uint)System.Text.Encoding.UTF8.GetByteCount(name)), .. System.Text.Encoding.UTF8.GetBytes(name)];

    public static byte[] Unsigned(uint value)
    {
        var output = new List<byte>();
        do
        {
            var next = (byte)(value & 0x7f);
            value >>= 7;
            output.Add(value == 0 ? next : (byte)(next | 0x80));
        }
        while (value != 0);
        return [.. output];
    }

    public static byte[] Signed(int value)
    {
        var output = new List<byte>();
        while (true)
        {
            var next = (byte)(value & 0x7f);
            value >>= 7;
            if ((value == 0 && (next & 0x40) == 0) || (value == -1 && (next & 0x40) != 0))
            {
                output.Add(next);
                return [.. output];
            }
            output.Add((byte)(next | 0x80));
        }
    }

    private static uint Read(byte[] bytes, ref int at)
    {
        var value = 0u;
        for (var shift = 0; ; shift += 7)
        {
            var next = bytes[at++];
            value |= (uint)(next & 0x7f) << shift;
            if ((next & 0x80) == 0) return value;
        }
    }

    private static void Section(List<byte> module, byte id, byte[] payload)
    {
        module.Add(id);
        module.AddRange(Unsigned((uint)payload.Length));
        module.AddRange(payload);
    }
}
