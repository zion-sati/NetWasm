// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// Upstream code reaches small helpers through long chains of AggressiveInlining
// calls: ordinal ignore-case search reads CharUnicodeInfo's table getters six
// calls down. Here a table getter sits five calls below the loop. The general
// rounds stop three calls down, and the small-callee rounds past them inline the
// rest, so the loop makes no call and reads the table's RVA data directly.
public sealed partial class DeepSmallCalleeInliningCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        public static class EntryPoint
        {
            private static ReadOnlySpan<byte> Table => new byte[] { 3, 1, 4, 1, 5, 9, 2, 6, 5, 3, 5, 8, 9, 7, 9, 3 };

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Read(int index) => Unsafe.Add(ref MemoryMarshal.GetReference(Table), index & 15);

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Level4(int value) => Read(value) + 1;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Level3(int value) => Level4(value ^ 5) * 2;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Level2(int value) => Level3(value + 3) - value;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Level1(int value) => Level2(value) ^ Level2(value + 1);

            public static int Run(int input)
            {
                var sum = 0;
                for (var i = 0; i < 256 + input; i++) sum = unchecked(sum * 31 + Level1(i));
                return sum;
            }
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.None)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.None)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void SpeedBuildsInlineSmallCalleesBelowTheGeneralDepth(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("DeepSmallCalleeInlining", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        if (preset == FinalWasmOptimization.O3)
        {
            var module = Path.Combine(assets.Directory, "application.wasm");
            File.WriteAllBytes(module, result.ApplicationModule);
            using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
            var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
            Assert.True(printed.ExitCode == 0, printed.StandardError);
            Assert.DoesNotMatch(HelperCall(), printed.StandardOutput);
        }

        // The checksums, as desktop .NET computes them.
        foreach (var (input, expected) in new[] { (0, 1253770176), (1, 212169797), (7, -625300425) })
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    [GeneratedRegex(@"call \$EntryPoint::(Level[1-4]|Read|get_Table)\b")]
    private static partial Regex HelperCall();

    // A callee within .NET's always-inline size inlines in the small-callee rounds too, as the JIT inlines one at any
    // depth, also when specialization made it more instructions than a small callee: int.CompareTo's two ifs become
    // two selects in 17. A sort's binary search compares four calls below its loop, through the sort library's span
    // and struct comparer, which ask to be inlined, so the general rounds end before they reach CompareTo; as a call,
    // it took the compared value's address at every step.
    private const string SortSource = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        public interface ISortContext
        {
            void OnCompare(int i, int j, int result);
        }

        public readonly struct NullContext : ISortContext
        {
            public void OnCompare(int i, int j, int result) { }
        }

        public readonly struct ComparableComparer<T> : IComparer<T> where T : IComparable<T>
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public int Compare(T? x, T? y)
            {
                if (x == null) return y == null ? 0 : -1;
                return x.CompareTo(y!);
            }
        }

        // A sort library's view of the elements: it compares through its comparer, and reports to a context that a
        // visualizer observes and a benchmark leaves empty.
        public readonly ref struct SortSpan<T, TComparer, TContext>
            where TComparer : IComparer<T>
            where TContext : ISortContext
        {
            private readonly Span<T> _span;
            private readonly ref T _ref;
            private readonly TContext _context;
            private readonly TComparer _comparer;

            public SortSpan(Span<T> span, TContext context, TComparer comparer)
            {
                _span = span;
                _ref = ref span[0];
                _context = context;
                _comparer = comparer;
            }

            public int Length => _span.Length;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public T Read(int i) => Unsafe.Add(ref _ref, (nint)(uint)i);

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public int Compare(T value, int i)
            {
                if (typeof(TContext) != typeof(NullContext))
                {
                    var result = _comparer.Compare(value, _span[i]);
                    _context.OnCompare(-1, i, result);
                    return result;
                }
                return _comparer.Compare(value, Unsafe.Add(ref _ref, (nint)(uint)i));
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void Swap(int i, int j) => (_span[i], _span[j]) = (_span[j], _span[i]);
        }

        // Fun-Sort: for each cell, binary-search the unsorted array for its content and swap the inverted pair the search
        // lands on, until the search comes back to the cell.
        public static class FunSort
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Sort<T, TComparer, TContext>(Span<T> span, TComparer comparer, TContext context)
                where TComparer : IComparer<T>
                where TContext : ISortContext
            {
                if (span.Length <= 1) return;
                var s = new SortSpan<T, TComparer, TContext>(span, context, comparer);
                for (var i = 0; i < span.Length; i++)
                {
                    while (true)
                    {
                        var h = Search(s, i);
                        if (h == i) break;
                        if (h > i) s.Swap(i, h - 1); else s.Swap(h, i);
                    }
                }
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Search<T, TComparer, TContext>(in SortSpan<T, TComparer, TContext> s, int i)
                where TComparer : IComparer<T>
                where TContext : ISortContext
            {
                var x = s.Read(i);
                var low = -1;
                var high = s.Length;
                while (high - low > 1)
                {
                    var middle = low + ((high - low) >> 1);
                    var c = s.Compare(x, middle);
                    if (c < 0 || (c == 0 && i <= middle)) high = middle; else low = middle;
                }
                return high;
            }
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var data = new int[300 + input];
                var wide = new long[data.Length];
                uint state = 2463534242u + (uint)input;
                for (var i = 0; i < data.Length; i++)
                {
                    state ^= state << 13; state ^= state >> 17; state ^= state << 5;
                    data[i] = (int)(state % 1000003) - 500000;
                    wide[i] = (long)data[i] << 24;
                }
                FunSort.Sort(data.AsSpan(), new ComparableComparer<int>(), new NullContext());
                FunSort.Sort(wide.AsSpan(), new ComparableComparer<long>(), new NullContext());
                var checksum = 0;
                for (var i = 0; i < data.Length; i++)
                {
                    if (i > 0 && (data[i - 1] > data[i] || wide[i - 1] > wide[i])) return -1;
                    checksum = checksum * 31 + data[i] + (int)(wide[i] >> 24);
                }
                return checksum;
            }
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O2)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void ACalleeOfTheAlwaysInlineSizeInlinesBelowTheGeneralDepth(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("AlwaysSizeDeepCallee", SortSource);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        var printed = Print(assets, result);
        // A generic method's instance is named by its token and type arguments.
        Assert.DoesNotContain("call $System.Int32::CompareTo",
            Function(printed, "]FunSort::0x", "ComparableComparer`1<primitive:i4>"));
        Assert.DoesNotContain("call $System.Int64::CompareTo",
            Function(printed, "]FunSort::0x", "ComparableComparer`1<primitive:i8>"));

        // As desktop .NET computes them.
        foreach (var (input, expected) in new[] { (0, -416526526), (1, -1425385908), (5, 2059214016) })
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    private static string Print(TestAssets assets, CompilationResult result)
    {
        var module = Path.Combine(assets.Directory, "application.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return printed.StandardOutput;
    }

    // The function whose name contains every one of `parts`, quoted or not.
    private static string Function(string printed, params string[] parts)
    {
        var functions = Regex.Matches(printed, @"\(func \$[^\n]*.*?(?=\n  \(func |\n  \(type |\z)", RegexOptions.Singleline);
        var function = functions.FirstOrDefault(candidate =>
        {
            var header = candidate.Value[..candidate.Value.IndexOf('\n')];
            return parts.All(header.Contains);
        });
        Assert.True(function is not null, $"{string.Join(", ", parts)} was not emitted. Functions: " + string.Join("\n",
            printed.Split('\n').Where(line => line.Contains("(func ") && line.Contains("FunSort"))));
        return function!.Value;
    }
}
