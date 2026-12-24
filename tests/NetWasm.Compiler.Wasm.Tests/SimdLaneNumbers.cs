// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

namespace NetWasm.Compiler.Wasm.Tests;

// The WebAssembly numbers of a lane shape's SIMD instructions, written out from the specification, as the tests render them.
internal static class SimdLaneNumbers
{
    public static int Count(string shape) => shape switch { "I8" => 16, "I16" => 8, "I32" or "F32" => 4, _ => 2 };

    public static string Splat(string shape) => shape switch
    {
        "I8" => "f",
        "I16" => "10",
        "I32" => "11",
        "I64" => "12",
        "F32" => "13",
        _ => "14",
    };

    public static string Extract(string shape, bool isUnsigned) => (shape, isUnsigned) switch
    {
        ("I8", false) => "15",
        ("I8", true) => "16",
        ("I16", false) => "18",
        ("I16", true) => "19",
        ("I32", _) => "1b",
        ("I64", _) => "1d",
        ("F32", _) => "1f",
        _ => "21",
    };

    public static string Replace(string shape) => shape switch
    {
        "I8" => "17",
        "I16" => "1a",
        "I32" => "1c",
        "I64" => "1e",
        "F32" => "20",
        _ => "22",
    };

    // A vector built lane by lane from what each lane's push writes: the first lane splats, the others replace.
    public static string PerLane(string shape, Func<int, string> push) =>
        string.Join(',', Enumerable.Range(0, Count(shape)).Select(index =>
            $"{push(index)},{(index == 0 ? "simd " + Splat(shape) : $"simd {Replace(shape)} {index}")}"));

    // The lanes of the first argument added as a balanced tree, written after the postfix rule: after lane i comes one
    // add for each trailing zero of i + 1. A tree of pairs is the order of the hardware's horizontal adds.
    public static string Sum(string shape, bool isUnsigned, string add) =>
        string.Join(',', Enumerable.Range(0, Count(shape)).Select(index =>
            Lane(0, shape, isUnsigned, index) + string.Concat(Enumerable.Repeat(
                $",op {add}", index % 2 == 0 ? 0 : System.Numerics.BitOperations.TrailingZeroCount(index + 1)))));

    // One lane of an argument.
    public static string Lane(int argument, string shape, bool isUnsigned, int index) =>
        $"get {argument},simd {Extract(shape, isUnsigned)} {index}";
}
