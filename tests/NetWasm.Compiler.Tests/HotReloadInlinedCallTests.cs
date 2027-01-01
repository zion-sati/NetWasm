// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The first call of a method whose code is a few instructions in its place, or the first of it for a type that the edit adds.
public sealed class HotReloadInlinedCallTests(HotReloadProgramRunner programs)
{
    private const string Types = "public class Leaf { public int Side = 3; } public struct Point { public int X; public string Name; }";
    private readonly HotReloadEditFollower _edits = new(programs, "HotReloadInlinedCalls");

    [Theory]
    // What the library's own generic methods call for the type.
    [InlineData("Resized(new Leaf[] { new Leaf { Side = value } })[0].Side")]
    [InlineData("Array.IndexOf(new Leaf[] { new Leaf(), null }, null)")]
    [InlineData("new List<Leaf> { new Leaf { Side = value }, new Leaf() }.ToArray().Length")]
    [InlineData("MemoryMarshal.GetArrayDataReference(new Point[] { new Point { X = value } }).X")]
    [InlineData("GC.AllocateUninitializedArray<Point>(value).Length + GC.AllocateUninitializedArray<Leaf>(2).Length")]
    [InlineData("Unsafe.Unbox<Point>(new Point { X = value }).X")]
    public void OfAnAddedTypeIsServed(string asked) => Follow(asked);

    [Theory]
    [InlineData("(int)(Math.Sqrt(value) * 100) + (int)Math.Floor(value * 1.5) + (int)Math.Ceiling(value * 1.5) + (int)Math.Truncate(value * 1.7)")]
    [InlineData("(int)Math.Round(value * 1.4) + (int)Math.Abs(value * -2.5) + (int)Math.CopySign(value * 1.0, -1.0)")]
    [InlineData("(int)Math.Max(value * 1.5, 2.0) + (int)Math.Min(value * 1.5f, 2.0f)")]
    [InlineData("BitConverter.SingleToInt32Bits(value) + (int)BitConverter.Int32BitsToSingle(0x40400000)")]
    [InlineData("(int)(BitConverter.DoubleToInt64Bits(value) >> 40) + (int)BitConverter.Int64BitsToDouble(0x4008000000000000)")]
    [InlineData("BitOperations.PopCount((uint)value) + BitOperations.LeadingZeroCount((uint)value) + BitOperations.TrailingZeroCount(value) + BitOperations.Log2((uint)value)")]
    [InlineData("(int)BitOperations.RotateLeft((uint)value, 3) + (int)BitOperations.RotateRight((uint)value, 30)")]
    [InlineData("Math.DivRem(value * 7, 4, out var rest) * 10 + rest")]
    public void OfANumberIsServed(string asked) => Follow(asked);

    private void Follow(string asked)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
            _edits.Follow(target, asked, "last, last", Source("", "0"), Source(Types, asked), Source(Types, $"1000 + ({asked})"));
    }

    private static string Source(string types, string asked) => $$"""
        using System;
        using System.Collections.Generic;
        using System.Numerics;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        public struct Seen { public int Side; }
        {{types}}
        public static class EntryPoint
        {
            private static T[] Resized<T>(T[] items) { Array.Resize(ref items, items.Length + 1); return items; }
            private static int Edit(int value) => {{asked}};
            private static bool Same<T>(T first, T second) => EqualityComparer<T>.Default.Equals(first, second);
            // What an app has long before its first edit: a boxed struct, a Type object and a comparer.
            private static int Known(object seen) => (seen.Equals(new Seen()) ? 1 : 2) + seen.GetType().Name.Length + (Same<object>(seen, null) ? 3 : 4) + (Same(new Seen(), new Seen()) ? 5 : 6);
            public static int Run(int value) => Edit(value) + Known(new Seen { Side = value }) + Resized(new string[1]).Length + Array.IndexOf(new[] { "a", "b" }, "b") + new List<string> { "a" }.ToArray().Length;
        }
        """;
}
