// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Units;

// A method that compares any two objects holds the comparison of every struct it can meet, whose declarations its own assembly
// does not see: a changed one compiles it anew. Every compile verifies, so a kept method is also emitted and compared.
public sealed class StructComparisonUnitTests
{
    private const string LibrarySource = """
        public static class Library
        {
            public static bool Same(object left, object right) => left.Equals(right);

            public static int Hash(object value) => value.GetHashCode();
        }
        """;

    private const string Padded = "public int X; public byte Low;";
    private const string OwnEquals = "public override bool Equals(object other) => other is Inner inner && inner.X == X;";
    private const string OwnHash = "public override int GetHashCode() => X;";

    private static string Program(string inner = Padded, string calls = "(Library.Same(values[0], values[1]) ? 1000 : 0) + Library.Hash(values[0])") => $$"""
        public struct Inner { {{inner}} }
        public struct Outer { public int Id; public Inner Inner; }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var values = new object[] { new Outer { Id = input }, new Outer { Id = 7 } };
                return {{calls}};
            }
        }
        """;

    public static TheoryData<string, string, string> Edits => new()
    {
        { "adds a field in padding", Program(), Program(Padded + "public byte High;") },
        { "makes a field a number with fractions", Program(), Program("public float X; public byte Low;") },
        { "adds an Equals", Program(), Program(Padded + OwnEquals) },
        { "removes an Equals", Program(Padded + OwnEquals), Program() },
        { "adds a GetHashCode to an Equals", Program(Padded + OwnEquals), Program(Padded + OwnEquals + OwnHash) },
        { "adds one where only hash codes are asked", Program(Padded + OwnEquals, "Library.Hash(values[0])"),
            Program(Padded + OwnEquals + OwnHash, "Library.Hash(values[0])") },
    };

    [Theory]
    [MemberData(nameof(Edits))]
    public void AnEditOfAStructCompilesItsComparisonsAnew(string edit, string source, string edited)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            using var assets = TestAssets.Create();
            var library = assets.CompileSourceWithPortablePdb("Library", LibrarySource);
            var memory = new UnitStoreMemory();
            foreach (var compiled in new[] { source, edited, source })
            {
                var options = new CompilerOptions(assets.CompileSourceWithPortablePdb(Name, compiled, references: [library]),
                    [assets.CoreLib, library], "EntryPoint", "Run", [], Target: target, Optimization: FinalWasmOptimization.O0);
                var clean = Compile(new ServiceCollection().AddNetWasmCompiler(), options);
                var again = Compile(new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory),
                    options with { IntermediateOutputPath = Name, CompiledUnits = true, VerifyCompiledUnits = true });

                Assert.True(clean.ApplicationModule.AsSpan().SequenceEqual(again.ApplicationModule),
                    $"An edit that {edit}: the module differs from a clean compile's.");
            }
        }
    }

    private const string Name = "Program";

    private static ModuleCompilationResult Compile(IServiceCollection services, CompilerOptions options)
    {
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<INetWasmModuleCompiler>().Compile(options);
    }
}
