// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A local stored through its address at the join of an inlined callee's branches, the address pushed under them, is
// stored as the local (LocalAddressDereferenceFolder across a join, StackValueOrigins): IDEA's MUL(ref x, y) leaves x's
// address under mul's arms, a compound assignment's dup of a reference under a conditional's arms, and a narrow local's
// store at the join truncates first. A struct local's field stored there splits as well (StructLocalScalarReplacer),
// and so does a span an out parameter's inlined store copies whole from a constructor's arms. So Cipher, Accumulate and
// Track keep no value frame at O3 and Oz, and Summed none at O3, which inlines its span test. A store whose address
// comes from two locals on two paths, and a local whose address a call also takes on one path, keep their addresses.
// Every result is desktop .NET 11's.
public sealed partial class JoinedAddressStoreCompilationTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        public static class EntryPoint
        {
            // IDEA's encryption, as BouncyCastle's managed IDEA engine writes it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Cipher(byte[] xin, byte[] xout, char[] z)
            {
                char x1, x2, x3, x4, t1, t2;
                var r = 8;
                var idx = 0;
                unchecked
                {
                    x1 = (char)(xin[0] | (xin[1] << 8));
                    x2 = (char)(xin[2] | (xin[3] << 8));
                    x3 = (char)(xin[4] | (xin[5] << 8));
                    x4 = (char)(xin[6] | (xin[7] << 8));
                    do
                    {
                        MUL(ref x1, z[idx++]);
                        x2 += z[idx++];
                        x3 += z[idx++];
                        MUL(ref x4, z[idx++]);
                        t2 = (char)(x1 ^ x3);
                        MUL(ref t2, z[idx++]);
                        t1 = (char)(t2 + (x2 ^ x4));
                        MUL(ref t1, z[idx++]);
                        t2 = (char)(t1 + t2);
                        x1 ^= t1;
                        x4 ^= t2;
                        t2 ^= x2;
                        x2 = (char)(x3 ^ t1);
                        x3 = t2;
                    } while (--r != 0);
                    MUL(ref x1, z[idx++]);
                    xout[0] = (byte)x1;
                    xout[1] = (byte)(x1 >> 8);
                    xout[2] = (byte)(x3 + z[idx]);
                    xout[3] = (byte)((x3 + z[idx++]) >> 8);
                    xout[4] = (byte)(x2 + z[idx]);
                    xout[5] = (byte)((x2 + z[idx++]) >> 8);
                    MUL(ref x4, z[idx]);
                    xout[6] = (byte)x4;
                    xout[7] = (byte)(x4 >> 8);
                }
            }

            private static char mul(char a, char b)
            {
                if (a != 0)
                {
                    if (b != 0)
                    {
                        var p = unchecked(a * b);
                        b = low16(p);
                        a = unchecked((char)(p >> 16));
                        return unchecked((char)(b - a + (b < a ? 1 : 0)));
                    }
                    return unchecked((char)(1 - a));
                }
                return unchecked((char)(1 - b));
            }

            private static char low16(int x) => (char)(x & 0xFFFF);

            private static void MUL(ref char x, char y) => x = mul(low16(x), y);

            // A compound assignment through a reference whose addend a conditional chooses, and a narrow reference
            // stored from a conditional's arms.
            private static void AddEither(ref int x, int a, bool negate) => x += negate ? -a : a * 3;

            private static void ShiftEither(ref short x, int a) => x = (short)(a > 0 ? x << 1 : x >> 1);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Accumulate(int seed, int n)
            {
                var total = seed;
                var narrow = (short)(seed * 4099);
                for (var i = 0; i < n; i++)
                {
                    AddEither(ref total, i * seed, (i & 1) != 0);
                    ShiftEither(ref narrow, i - 3);
                    narrow ^= (short)(i * 1237);
                }
                return total * 31 + narrow;
            }

            private struct Point
            {
                public int X;
                public int Y;
            }

            // A field stored from a conditional through a reference to its struct.
            private static void Clamp(ref Point p, int a) => p.X = a > 1000 ? 1000 : a < -1000 ? -1000 : a;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Track(int seed, int n)
            {
                var p = new Point { X = seed, Y = seed * 2 };
                for (var i = 0; i < n; i++)
                {
                    Clamp(ref p, p.X * 3 + i - 7);
                    p.Y += p.X;
                }
                return p.X * 31 + p.Y;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Peek(ref int x)
            {
                x += 5;
                return x * 2;
            }

            // The address of a local on one path also goes to a call that is not inlined.
            private static void Chosen(ref int x, bool keep, int v) => x = keep ? v : Peek(ref x);

            // The stored-through address comes from a or b, as the path decides.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Pick(int seed, int n)
            {
                var a = seed;
                var b = seed * 3;
                for (var i = 0; i < n; i++)
                {
                    ((i & 1) != 0 ? ref a : ref b) += i;
                    Chosen(ref a, i % 3 == 0, i * 11);
                }
                return a * 7 + b;
            }

            // An out parameter's whole store of a span an inlined conversion's constructor builds on two arms, on
            // each of the paths that set it, as Enumerable.Sum's span test leaves it, read whole by a call after.
            private static bool TrySpan(IEnumerable<int> source, out ReadOnlySpan<int> span)
            {
                var result = true;
                if (source.GetType() == typeof(int[]))
                {
                    span = (int[])source;
                }
                else if (source.GetType() == typeof(List<int>))
                {
                    span = CollectionsMarshal.AsSpan((List<int>)source);
                }
                else
                {
                    span = default;
                    result = false;
                }
                return result;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Total(ReadOnlySpan<int> span)
            {
                var sum = 0;
                foreach (var value in span) sum = sum * 31 + value;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Summed(IEnumerable<int> source)
            {
                if (TrySpan(source, out var span)) return Total(span);
                var sum = 0;
                foreach (var value in source) sum = sum * 37 + value;
                return sum;
            }

            public static int Run(int input)
            {
                var z = new char[52];
                for (var i = 0; i < z.Length; i++) z[i] = (char)(i * 977 + input * 40503);
                var plain = new byte[8];
                for (var i = 0; i < plain.Length; i++) plain[i] = (byte)(i * 31 + input);
                var output = new byte[8];
                var hash = 17;
                Cipher(plain, output, z);
                foreach (var b in output) hash = hash * 31 + b;
                // An all-zero block and key take mul's zero arms.
                Cipher(new byte[8], output, new char[52]);
                foreach (var b in output) hash = hash * 31 + b;
                hash = hash * 31 + Summed(new[] { input, input * 3, 7, input ^ 0x5A5A }) * 5 +
                    Summed(new List<int> { input, 9, input >> 2 }) * 3 + Summed(new HashSet<int> { input, 4 });
                return hash * 31 + Accumulate(input, 9 + (input & 7)) * 7 + Pick(input, 7) + Track(input, 12) * 3;
            }
        }
        """;

    public static TheoryData<WasmTarget, FinalWasmOptimization> Builds() => new()
    {
        { WasmTarget.Wasm32, FinalWasmOptimization.O3 },
        { WasmTarget.Wasm64, FinalWasmOptimization.O3 },
        { WasmTarget.Wasm32, FinalWasmOptimization.Oz },
        { WasmTarget.Wasm64, FinalWasmOptimization.Oz },
        { WasmTarget.Wasm32, FinalWasmOptimization.None },
        { WasmTarget.Wasm64, FinalWasmOptimization.None },
    };

    // Desktop .NET 11.0.0's results.
    private static readonly (int Input, int Expected)[] Cases =
        [(0, -1458229562), (1, -652948456), (5, 166969541), (77, -228633649), (255, 188134654), (-3, -953536260),
            (40000, 1783068322)];

    [Theory]
    [MemberData(nameof(Builds))]
    public void LocalsStoredThroughAddressesAtJoinsMatchDesktop(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"JoinedAddressStore_{target}_{preset}", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        if (preset != FinalWasmOptimization.None)
        {
            var framed = Framed(assets, result);
            Assert.True(framed.Count == 4, string.Join(", ", framed.Keys));
            // Oz calls the span test, which takes the span's address, rather than inlining it.
            Assert.All(
                framed.Where(function => preset == FinalWasmOptimization.O3 || function.Key != "$EntryPoint::Summed"),
                function => Assert.False(function.Value, $"{function.Key} enters a value frame"));
        }
        foreach (var (input, expected) in Cases)
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    // Whether Cipher, Accumulate, Track and Summed enter a value frame.
    private static Dictionary<string, bool> Framed(TestAssets assets, CompilationResult result)
    {
        var module = Path.Combine(assets.Directory, $"application-{Guid.NewGuid():N}.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return FunctionHeader().Split(printed.StandardOutput).Skip(1)
            .Select(static function => (Name: function[..function.IndexOf(' ', StringComparison.Ordinal)], Body: function))
            .Where(static function => function.Name is "$EntryPoint::Cipher" or "$EntryPoint::Accumulate" or "$EntryPoint::Track" or
                "$EntryPoint::Summed")
            .ToDictionary(static function => function.Name, static function => FrameEnter().IsMatch(function.Body));
    }

    [GeneratedRegex(@"\n\s*\(func ")]
    private static partial Regex FunctionHeader();

    [GeneratedRegex(@"call \$\S*value_frame_enter")]
    private static partial Regex FrameEnter();
}
