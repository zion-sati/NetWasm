// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// The System library the SDK ships for barebones programs declares what C# itself asks for, so a program that uses the
// language's own features compiles against it and nothing else.
public sealed class BarebonesSystemLibraryCompilationTests
{
    private const string Program = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        [StructLayout(LayoutKind.Explicit)]
        public struct Bits { [FieldOffset(0)] public float Single; [FieldOffset(0)] public int Whole; }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct Packed { public byte First; public int Second; }

        public struct Point { public int X { get; init; } public int Y { get; init; } }

        [Flags] public enum Access { None, Read = 1, Write = 2 }

        [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)] public sealed class MarkAttribute : Attribute { }

        public interface IShape { int Area(); }
        public readonly struct Square : IShape
        {
            private readonly int _side;
            public Square(int side) { _side = side; }
            public int Area() => _side * _side;
        }

        public static class Shapes { public static int Twice<T>(this T shape) where T : struct, IShape => shape.Area() * 2; }

        public static unsafe class Entry
        {
            private static volatile int s_ready;

            [MethodImpl(MethodImplOptions.NoInlining), Mark, Mark]
            private static int Sum(in Point point) => point.X + point.Y;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int SizeOf<T>() where T : unmanaged => sizeof(T);

            [UnmanagedCallersOnly(EntryPoint = "structs")]
            public static int Structs(int input) => new Square(input).Twice() + Sum(new Point { X = 100, Y = 200 }) + SizeOf<Packed>();

            [UnmanagedCallersOnly(EntryPoint = "bits")]
            public static int BitsOf(int input) => new Bits { Single = input }.Whole;

            [UnmanagedCallersOnly(EntryPoint = "state")]
            public static int State(int input)
            {
                s_ready += input;
                return s_ready * 10 + (int)(Access.Read | Access.Write);
            }

            [UnmanagedCallersOnly(EntryPoint = "at")]
            public static int At(int index) => "barebones"[index];

            private static int? Half(int value) => value % 2 == 0 ? value / 2 : null;

            [UnmanagedCallersOnly(EntryPoint = "half")]
            public static int HalfOrLess(int value) => (Half(value) ?? -1) + (Half(value) is int half ? half * 10 : 0);

            [UnmanagedCallersOnly(EntryPoint = "value")]
            public static int Value(int value) => (int)Half(value);

            [UnmanagedCallersOnly(EntryPoint = "unread")]
            public static int Unread(int value)
            {
                _ = Half(value).Value;
                return 5;
            }

            [UnmanagedCallersOnly(EntryPoint = "comma")]
            public static int IsComma(byte character) => character == ',' ? 1 : 0;

            [UnmanagedCallersOnly(EntryPoint = "limit")]
            public static int Limit(int value) => value switch
            {
                0 => char.MinValue + sbyte.MinValue + byte.MinValue + short.MinValue + ushort.MinValue,
                1 => char.MaxValue + sbyte.MaxValue + byte.MaxValue + short.MaxValue + ushort.MaxValue,
                2 => int.MinValue,
                3 => int.MaxValue,
                4 => unchecked((int)(uint.MaxValue - uint.MinValue)),
                5 => (int)(long.MinValue >> 32) + (int)(ulong.MinValue >> 32),
                _ => (int)(long.MaxValue >> 32) - (int)(ulong.MaxValue >> 63),
            };

            [UnmanagedCallersOnly(EntryPoint = "text")]
            public static int Text(int seed)
            {
                string text = seed > 0 ? "barebones" : "";
                int hash = text.Length;
                fixed (char* source = text) for (int i = 0; i < text.Length; i++) hash = hash * 31 + source[i];
                return hash;
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm64)]
    public void TheLanguageNeedsNothingElse(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        // nwc implements the string's members in the library of this name.
        var library = assets.CompileSourceWithoutCoreLib("NetWasm.CoreLib",
            File.ReadAllText(Path.Combine(assets.Root, "src", "NetWasm.Barebones", "System.cs")));
        var compiled = BarebonesModule.Compile(
            assets.CompileSourceWithoutCoreLib("BarebonesLanguage", Program, library), [library], optimization, target);

        var run = BarebonesModule.Call(compiled, assets.Directory,
            ["structs", 7], ["bits", 1], ["state", 4], ["at", 4], ["at", 9], ["at", -1], ["text", 1], ["text", 0],
            ["half", 8], ["half", 7], ["value", 8], ["value", 7], ["unread", 8], ["unread", 7],
            ["comma", 44], ["comma", 45], ["limit", 0], ["limit", 1], ["limit", 2], ["limit", 3], ["limit", 4], ["limit", 5], ["limit", 6]);

        var hash = "barebones".Aggregate("barebones".Length, static (sum, value) => unchecked(sum * 31 + value));
        Assert.Equal(["403", $"{BitConverter.SingleToInt32Bits(1f)}", "43", $"{(int)'b'}", "trap", "trap", $"{hash}", "0",
            "44", "-1", "4", "trap", "5", "trap", "1", "0",
            $"{char.MinValue + sbyte.MinValue + byte.MinValue + short.MinValue + ushort.MinValue}",
            $"{char.MaxValue + sbyte.MaxValue + byte.MaxValue + short.MaxValue + ushort.MaxValue}", $"{int.MinValue}", $"{int.MaxValue}",
            "-1", $"{int.MinValue}", $"{int.MaxValue - 1}"], run.Results);
        Assert.Empty(run.Imports);
    }

    // A command for any engine with WASI Preview 1: it exports _start and writes through WASI itself.
    [Theory]
    [InlineData(FinalWasmOptimization.O0, 1000)]
    [InlineData(FinalWasmOptimization.O3, 270)]
    [InlineData(FinalWasmOptimization.Oz, 245)]
    public void AProgramPrintsThroughWasi(FinalWasmOptimization optimization, int most)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileSourceWithoutCoreLib("NetWasm.CoreLib",
            File.ReadAllText(Path.Combine(assets.Root, "src", "NetWasm.Barebones", "System.cs")));
        var compiled = BarebonesModule.Compile(assets.CompileSourceWithoutCoreLib("BarebonesConsole", """
            using System.Runtime.InteropServices;

            public static unsafe class Program
            {
                private struct Buffer { public byte* Data; public int Length; }

                [DllImport("wasi_snapshot_preview1", EntryPoint = "fd_write"), WasmImportLinkage]
                private static extern int Write(int file, Buffer* buffers, int count, int* written);

                [UnmanagedCallersOnly(EntryPoint = "_start")]
                public static void Start()
                {
                    byte* text = stackalloc byte[] { (byte)'4', (byte)'2', (byte)'\n' };
                    Buffer buffer;
                    buffer.Data = text;
                    buffer.Length = 3;
                    int written;
                    Write(1, &buffer, 1, &written);
                }
            }
            """, library), [library], optimization);

        Assert.Equal("42\n", BarebonesModule.RunCommandInWasmtime(compiled, assets.Directory));
        Assert.InRange(compiled.ApplicationModule.Length, 1, most);
    }
}
