// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// Three methods that ask to be inlined call each other round a cycle. Each is inlined into Run once: the call back to
// the first, copied out of all three, stays a call, as .NET's JIT keeps a call of a method anywhere on its inline chain.
// A check of the caller alone let each round inline the cycle again, as deep as the rounds went. O1 inlines what asks
// to be inlined and leaves Binaryen's inliner off, so Run's text is the managed inliner's; every level computes what
// desktop .NET does.
public sealed partial class RecursiveInliningCompilationTests
{
    private const string Source = """
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int First(int n) => n <= 0 ? 0 : Second(n - 1) + 100;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Second(int n) => n <= 0 ? 0 : Third(n - 1) + 200;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Third(int n) => n <= 0 ? 0 : First(n - 1) + 300;

            public static int Run(int input) => First(input);
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O1)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    public void ACycleOfCallsIsInlinedOnceRoundTheCycle(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("RecursiveInlining", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        if (preset == FinalWasmOptimization.O1)
        {
            AssertRunInlinesTheCycleOnce(assets, result);
        }

        // The sums, as desktop .NET computes them.
        foreach (var (input, expected) in new[] { (0, 0), (1, 100), (3, 600), (7, 1300), (10, 1900) })
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    private static void AssertRunInlinesTheCycleOnce(TestAssets assets, CompilationResult result)
    {
        var module = Path.Combine(assets.Directory, "application.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        var run = Function(printed.StandardOutput, "EntryPoint::Run");
        Assert.Single(Call().Matches(run));
        Assert.Equal("First", Call().Match(run).Groups[1].Value);
        foreach (var added in new[] { 100, 200, 300 })
        {
            Assert.Single(Regex.Matches(run, $@"i32\.const {added}\b"));
        }
    }

    // The text of the named function, up to the next function.
    private static string Function(string module, string name)
    {
        var start = module.IndexOf($"(func ${name} ", StringComparison.Ordinal);
        Assert.True(start >= 0, $"no function {name}");
        var end = module.IndexOf("\n  (func ", start + 1, StringComparison.Ordinal);
        return end < 0 ? module[start..] : module[start..end];
    }

    [GeneratedRegex(@"call \$EntryPoint::(First|Second|Third)\b")]
    private static partial Regex Call();
}
