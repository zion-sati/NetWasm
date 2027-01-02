// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A compile server and a test host compile many programs in one process, which share the compiler's tables of types. Two programs
// whose assembly and types have the same names, but other contents, must not see each other's: compiled in turn or at the same
// time, each gives the module it gave before the other and does what it does on desktop.
public sealed class SideBySideCompilationTests
{
    private const string Small = """
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        namespace SideBySide;
        public enum Color : byte { Red, Green, Blue }
        public struct Item { public int Size; }
        public struct Pair<TFirst, TSecond> { public TFirst First; public TSecond Second; }
        public static class EntryPoint
        {
            public static int[] Results() => new[] { Run(41) };
            public static int Run(int input)
            {
                var items = new List<Item> { new() { Size = input }, new() { Size = 2 } };
                var pairs = new Dictionary<Color, Pair<Item[], Color>> { [Color.Blue] = new() { First = items.ToArray(), Second = Color.Green } };
                var copy = items[0];
                copy.Size++;
                object pair = pairs[Color.Blue];
                return pairs[Color.Blue].First[0].Size + 100 * (int)pairs[Color.Blue].Second + 1000 * Unsafe.SizeOf<Pair<int, Color>>() +
                    (typeof(Item).IsValueType ? 100_000 : 0) + (pair is Pair<Item[], Color> ? 1_000_000 : 0) + (typeof(Color) == pairs[Color.Blue].Second.GetType() ? 2_000_000 : 0);
            }
        }
        """;

    private const string Large = """
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        namespace SideBySide;
        public enum Color : long { Red, Green, Blue }
        public class Item { public int Size; }
        public struct Pair<TFirst, TSecond> { public long Before; public TFirst First; public TSecond Second; }
        public static class EntryPoint
        {
            public static int[] Results() => new[] { Run(41) };
            public static int Run(int input)
            {
                var items = new List<Item> { new() { Size = input }, new() { Size = 2 } };
                var pairs = new Dictionary<Color, Pair<Item[], Color>> { [Color.Blue] = new() { First = items.ToArray(), Second = Color.Green } };
                var copy = items[0];
                copy.Size++;
                object pair = pairs[Color.Blue];
                return pairs[Color.Blue].First[0].Size + 100 * (int)pairs[Color.Blue].Second + 1000 * Unsafe.SizeOf<Pair<int, Color>>() +
                    (typeof(Item).IsValueType ? 100_000 : 0) + (pair is Pair<Item[], Color> ? 1_000_000 : 0) + (typeof(Color) == pairs[Color.Blue].Second.GetType() ? 2_000_000 : 0);
            }
        }
        """;

    // Each case has names of its own, so its first compile meets nothing of theirs in the tables.
    [Theory]
    [InlineData(FinalWasmOptimization.O0, false)]
    [InlineData(FinalWasmOptimization.O0, true)]
    [InlineData(FinalWasmOptimization.O3, false)]
    [InlineData(FinalWasmOptimization.O3, true)]
    public async Task ProgramsWithTheSameNamesDoNotMix(FinalWasmOptimization optimization, bool largeFirst)
    {
        var token = TestContext.Current.CancellationToken;
        var name = $"SideBySide{optimization}{(largeFirst ? "Large" : "Small")}First";
        var (firstSource, secondSource) = largeFirst ? (Large, Small) : (Small, Large);
        using var firstAssets = TestAssets.Create();
        using var secondAssets = TestAssets.Create();
        var first = new Program(firstAssets, name, firstSource.Replace("SideBySide", name, StringComparison.Ordinal), optimization);
        var second = new Program(secondAssets, name, secondSource.Replace("SideBySide", name, StringComparison.Ordinal), optimization);

        var firstModule = first.Compile();
        var secondModule = second.Compile();
        var firstAgain = first.Compile();
        var together = await Task.WhenAll(Task.Run(first.Compile, token), Task.Run(second.Compile, token));

        Assert.Equal(firstModule, firstAgain);
        Assert.Equal(firstModule, together[0]);
        Assert.Equal(secondModule, together[1]);
        Assert.Equal(first.Desktop("First"), first.Run());
        Assert.Equal(second.Desktop("Second"), second.Run());
    }

    private sealed class Program(TestAssets assets, string name, string source, FinalWasmOptimization optimization)
    {
        private readonly string _entryPoint = name + ".EntryPoint";
        private readonly string _assembly = assets.CompileSource(name, source);

        public byte[] Compile() =>
        [
            .. NetWasmCompiler.Compile(new CompilerOptions(_assembly, [assets.CoreLib], _entryPoint, "Run", [],
                WasmTarget.Wasm32, Optimization: optimization)).ApplicationModule,
        ];

        public int Desktop(string suffix) => Assert.Single(InProcessDesktopResults.Of(source, name + "Desktop" + suffix, _entryPoint));

        public int Run()
        {
            ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);
            return executor.Execute(new CompilationScenario(name + "Run", source, _entryPoint, true, WasmTarget.Wasm32, 41, []) { Optimization = optimization });
        }
    }
}
