// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Merging;
using NetWasm.Compiler.ComponentModel.SimilarFunctions;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions;

// Modules and code for the similar function tests.
internal static class SimilarFunctionModules
{
    public const byte I32 = 0x7f, I64 = 0x7e, F32 = 0x7d, F64 = 0x7c;
    public const byte Drop = 0x1a, Add = 0x6a;

    // The types most tests use: (i32) -> i32, () -> () and (i64) -> i32.
    public static readonly byte[][] Types = [FuncType([I32], [I32]), FuncType([], []), FuncType([I64], [I32])];

    public static byte[] Get(uint local) => [0x20, .. U(local)];

    public static byte[] Set(uint local) => [0x21, .. U(local)];

    public static byte[] Tee(uint local) => [0x22, .. U(local)];

    public static byte[] Const(uint value) => [0x41, .. S(value)];

    public static byte[] Const64(uint value) => [0x42, .. S(value)];

    public static byte[] Call(uint function) => [0x10, .. U(function)];

    public static byte[] CallIndirect(uint type, uint table) => [0x11, .. U(type), .. U(table)];

    // A module of functions alone: the type of each and its body with its length.
    public static byte[] FunctionModule(params (uint Type, byte[] Body)[] functions) => Module(
        Section(1, Vec(Types)),
        Section(3, Vec([.. functions.Select(function => U(function.Type))])),
        Section(10, Vec([.. functions.Select(function => function.Body)])));

    public static uint[] TypesOf(params (uint Type, byte[] Body)[] functions) => [.. functions.Select(function => function.Type)];

    // The bodies of a module, each without its length.
    public static List<byte[]> Bodies(byte[] module) =>
        [.. WasmMergeModule.Parse(new WasmMergeInput("test", module)).Bodies.Select(body => module.AsSpan(body.Start, body.Length).ToArray())];

    // A body without its length.
    public static byte[] Content(byte[] body)
    {
        var at = 0;
        WasmMergeRead.Unsigned(body, ref at);
        return body[at..];
    }

    // Copies of one function that hold the given values at its places, all of one opcode unless given.
    public static WasmSimilarFunctions Copies(byte[] opcodes, params long[][] values) =>
        new(0, [.. values.Select((copy, function) => new WasmFunctionCopy(function, new(0, 1000),
            [.. copy.Select((value, place) => new WasmFunctionPlace(place * 3, place * 3 + 3, opcodes[place], value))]))]);
}
