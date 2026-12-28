// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Units;

// A type whose fields share an address decides how methods compile that never name it, in the libraries too: a program that
// gains one, or whose fields change their types, takes no unit from before.
public sealed class OverlappingReferenceUnitTests
{
    private const string Library = """
        public interface ISpecial { }
        public interface IOther { int Value(); }
        public sealed class K1 : ISpecial { public int Number = 70; }
        public sealed class K2 : IOther { public int Number = 5; public int Value() => Number; }

        public static class Asker
        {
            public static int Ask(ISpecial held) =>
                (held.GetType() == typeof(K1) ? 1 : 2) * 1000 + (held is IOther other ? other.Value() : 0);
        }
        """;

    private const string Apart = "[FieldOffset(0)] public object Any; [FieldOffset(8)] public ISpecial Held;";
    private const string Shared = "[FieldOffset(0)] public object Any; [FieldOffset(0)] public ISpecial Held;";

    private static string Program(string both, string held) => $$"""
        using System.Runtime.InteropServices;

        {{both}}

        public static class EntryPoint
        {
            private static object s_other = new K2();
            private static ISpecial s_special = new K1();

            public static int Run(int input) => Asker.Ask({{held}}) + (s_other is IOther other ? other.Value() : 0);
        }
        """;

    private static string Both(string fields) => $"[StructLayout(LayoutKind.Explicit)] public struct Both {{ {fields} }}";

    [Theory]
    [InlineData(false, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm64)]
    public void AMethodThatNeverNamesTheTypeIsCompiledAsInACleanBuild(bool verify, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var library = assets.CompileOptimizedSource("Library", Library);
        const string Stored = "new Both { Any = input == 0 ? s_special : s_other }.Held";
        (string Step, string Source)[] steps =
        [
            ("no such type", Program("", "s_special")),
            ("fields apart", Program(Both(Apart), "s_special")),
            ("fields at one address", Program(Both(Shared), Stored)),
            ("no such type again", Program("", "s_special")),
        ];
        var modules = new List<byte[]>();
        foreach (var (step, source) in steps)
        {
            var program = assets.CompileOptimizedSource("OverlappingReferenceUnits", source, library);
            var options = new CompilerOptions(program, [assets.CoreLib, library], "EntryPoint", "Run", [], Target: target, Optimization: FinalWasmOptimization.O0);
            var clean = Compile(new ServiceCollection().AddNetWasmCompiler(), options);
            var again = Compile(new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory),
                options with { IntermediateOutputPath = "OverlappingReferenceUnits", CompiledUnits = true, VerifyCompiledUnits = verify });

            Assert.True(clean.AsSpan().SequenceEqual(again), $"{step}: the module differs from a clean build's");
            modules.Add(clean);
        }
        Assert.Equal(modules[0], modules[3]);
        Assert.NotEqual(modules[0], modules[2]);
    }

    private static byte[] Compile(IServiceCollection services, CompilerOptions options)
    {
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<INetWasmModuleCompiler>().Compile(options).ApplicationModule;
    }
}
