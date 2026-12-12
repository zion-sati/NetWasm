// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A static method of a type that is not beforefieldinit stayed a call, as one that triggers the type's initialization,
// even where the type declares no initializer to run: Roslyn's <PrivateImplementationDetails>, whose helpers index every
// inline array (BigInteger's blocks in Dragon4, which "F2" formatting runs), and a static class without static fields.
// They inline now. A type with a static constructor still runs it before its method's body, which stays a call.
public sealed class TypeWithoutInitializerInliningCompilationTests
{
    private const string Source = """
        using System.Runtime.CompilerServices;

        [InlineArray(8)]
        public struct Eight
        {
            private int _element;
        }

        public static class Log
        {
            public static int Value;
        }

        // No static fields, so no initializer, and not beforefieldinit.
        public static class Plain
        {
            public static int Twice(int value) => value * 2;
        }

        // An explicit static constructor: strict initialization, which must run before Twice's body.
        public static class Strict
        {
            static Strict()
            {
                Log.Value = Log.Value * 10 + 1;
            }

            public static int Twice(int value)
            {
                Log.Value = Log.Value * 10 + 2;
                return value * 2;
            }
        }

        public static class Walks
        {
            // Indexing an inline array goes through Roslyn's <PrivateImplementationDetails> helpers.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Sum(int scale)
            {
                var values = new Eight();
                for (var index = 0; index < 8; index++)
                {
                    values[index] = index * scale + 1;
                }
                var sum = 0;
                foreach (var value in values)
                {
                    sum = sum * 3 + value;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Calls(int input)
            {
                Log.Value = 5;
                var plain = Plain.Twice(input);
                var strict = Strict.Twice(input) + Strict.Twice(input + 1);
                return Log.Value * 1000 + plain * 10 + strict;
            }
        }

        public static class EntryPoint
        {
            public static int Run(int input) => input < 10 ? Walks.Sum(input) : Walks.Calls(input);
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.None)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void StaticMethodsOfTypesWithoutAnInitializerInlineAndAStaticConstructorStillRunsFirst(
        WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("TypeWithoutInitializerInlining", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        if (preset == FinalWasmOptimization.O3)
        {
            Assert.DoesNotMatch(@"call \$[^\n]*<PrivateImplementationDetails>", Function(assets, result, "Walks::Sum"));
            var calls = Function(assets, result, "Walks::Calls");
            Assert.DoesNotMatch(@"call \$Plain::Twice", calls);
            Assert.Matches(@"call \$Strict::Twice", calls);
        }

        // As desktop .NET computes them, each input in a fresh process: inline array sums, and the static constructor's
        // mark (1) between the caller's 5 and the first call's 2.
        foreach (var (input, expected) in new[] { (0, 3280), (1, 4916), (7, 14732), (10, 5122242), (23, 5122554) })
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    private static string Function(TestAssets assets, CompilationResult result, string name)
    {
        var module = Path.Combine(assets.Directory, "application.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        var function = Regex.Match(printed.StandardOutput,
            $@"\(func \${Regex.Escape(name)}\b.*?(?=\n  \(func |\n  \(type |\z)", RegexOptions.Singleline);
        Assert.True(function.Success, $"{name} was not emitted.");
        return function.Value;
    }
}
