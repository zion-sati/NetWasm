// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A byte, sbyte, short, char or bool argument read or written through its address once inlining exposes it (a
// constrained CompareTo on a comparable argument, as SpanHelpers.BinarySearch makes; a compound assignment through a
// reference) is accessed as the argument (LocalAddressDereferenceFolder): it takes its width once at entry, as its frame
// copy would, and each store through the address truncates first. So Find and Bump keep no value frame at O3 and Oz,
// and every result is desktop .NET 11's.
public sealed partial class NarrowArgumentAddressCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            // The shape of SpanHelpers.BinarySearch: the comparable argument's CompareTo, a constrained call, reads it
            // through its address once inlined.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Find<T, TComparable>(ReadOnlySpan<T> span, TComparable comparable) where TComparable : IComparable<T>
            {
                var lo = 0;
                var hi = span.Length - 1;
                while (lo <= hi)
                {
                    var mid = (int)((uint)(hi + lo) >> 1);
                    var c = comparable.CompareTo(span[mid]);
                    if (c == 0) return mid;
                    if (c > 0) lo = mid + 1; else hi = mid - 1;
                }
                return ~lo;
            }

            // Compound assignments through a reference, which inlining turns into reads and writes through each
            // argument's address.
            private static void Add(ref byte r, int v) => r = (byte)(r + v);
            private static void Add(ref sbyte r, int v) => r = (sbyte)(r + v);
            private static void Add(ref short r, int v) => r = (short)(r + v);
            private static void Add(ref char r, int v) => r = (char)(r + v);
            private static void Flip(ref bool r) => r = !r;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Bump(byte b, sbyte s, short h, char c, bool f, int v)
            {
                for (var i = 0; i < 3; i++)
                {
                    Add(ref b, v);
                    Add(ref s, v);
                    Add(ref h, v * 251);
                    Add(ref c, v * 509);
                    Flip(ref f);
                }
                return b + s * 7 + h * 13 + c * 17 + (f ? 1 : 0) * 19 + b.CompareTo((byte)v) * 23 + s.CompareTo((sbyte)v) * 29;
            }

            public static int Run(int input)
            {
                var bytes = new byte[33];
                var chars = new char[33];
                var shorts = new short[33];
                var sbytes = new sbyte[33];
                for (var i = 0; i < 33; i++)
                {
                    bytes[i] = (byte)(i * 7);
                    chars[i] = (char)(i * 1993);
                    shorts[i] = (short)(i * 991 - 16000);
                    sbytes[i] = (sbyte)(i * 7 - 120);
                }
                var found = Find<byte, byte>(bytes, (byte)(input * 7)) +
                    Find<char, char>(chars, (char)(input * 1993)) * 3 +
                    Find<short, short>(shorts, (short)(input * 991 - 16000)) * 5 +
                    Find<sbyte, sbyte>(sbytes, (sbyte)(input * 7 - 120)) * 11;
                return found * 1000 + Bump((byte)(200 + input), (sbyte)(100 + input), (short)(32000 + input), (char)(65000 + input),
                    (input & 1) != 0, 77 + input);
            }
        }
        """;

    public static TheoryData<WasmTarget, FinalWasmOptimization> Builds() => new()
    {
        { WasmTarget.Wasm32, FinalWasmOptimization.O3 },
        { WasmTarget.Wasm64, FinalWasmOptimization.O3 },
        { WasmTarget.Wasm32, FinalWasmOptimization.Oz },
        { WasmTarget.Wasm32, FinalWasmOptimization.None },
    };

    // Desktop .NET 11.0.0's results.
    private static readonly (int Input, int Expected)[] Cases =
        [(0, 1196319), (5, 1476130), (32, 1005791), (40, 396519), (-3, 582402)];

    [Theory]
    [MemberData(nameof(Builds))]
    public void NarrowArgumentsReadAndWrittenThroughTheirAddressesMatchDesktop(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"NarrowArgumentAddress_{target}_{preset}", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        if (preset != FinalWasmOptimization.None)
        {
            var framed = Framed(assets, result);
            Assert.True(framed.Count == 5, string.Join(", ", framed.Keys));
            Assert.All(framed, function => Assert.False(function.Value, $"{function.Key} enters a value frame"));
        }
        foreach (var (input, expected) in Cases)
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    // Whether each of EntryPoint's Find instances and Bump enters a value frame. A generic method's instance is
    // named by its metadata token: Find is the fixture's first method.
    private static Dictionary<string, bool> Framed(TestAssets assets, CompilationResult result)
    {
        var module = Path.Combine(assets.Directory, $"application-{Guid.NewGuid():N}.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return FunctionHeader().Split(printed.StandardOutput).Skip(1)
            .Select(static function => (Name: function[..function.IndexOf(' ', StringComparison.Ordinal)], Body: function))
            .Where(static function => function.Name.Contains("]EntryPoint::0x06000001<", StringComparison.Ordinal) ||
                function.Name == "$EntryPoint::Bump")
            .ToDictionary(static function => function.Name, static function => FrameEnter().IsMatch(function.Body));
    }

    [GeneratedRegex(@"\n\s*\(func ")]
    private static partial Regex FunctionHeader();

    [GeneratedRegex(@"call \$\S*value_frame_enter")]
    private static partial Regex FrameEnter();
}
