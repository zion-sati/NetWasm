// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A table of string pairs written as a collection expression, as RegexCharClass's block table is: each store of each
// initializer goes into the array it has just allocated, at a constant index below its constant length.
public sealed class FreshArrayInitializerCompilationTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void StoresATablesInitializersWithoutChecks(WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("FreshArrayInitializer", Source);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: optimization));
        var initializer = compilation.Program.Methods.Values.Single(method =>
            method.Method.DeclaringType.FullName == "Table" && method.Method.Definition.Name == ".cctor").Body;
        var stores = initializer.Instructions
            .Where(instruction => instruction.Operation == CilOperation.StoreArrayElementReference)
            .Select(instruction => instruction.Offset).ToArray();
        Assert.Equal(9, stores.Length);
        Assert.All(stores, offset => Assert.Contains(offset, initializer.ArrayBoundsProof!.AccessOffsets));
        Assert.Equal(42, ExecuteWithStandardWasiNode(compilation.ApplicationModule,
            assets.Directory, 0, target, compilation.StaticDataEnd));
    }

    private const string Source = """
        public static class Table
        {
            public static readonly string[][] Blocks =
            [
                ["IsBasicLatin", "\u0000\u0080"],
                ["IsGreek", "ͰЀ"],
                ["IsCyrillic", "ЀԀ"],
            ];
        }
        public static class EntryPoint
        {
            public static int Run(int unused)
            {
                var total = 0;
                foreach (var block in Table.Blocks) total += block[0].Length + block[1][0];
                return total == 1933 ? 42 : 1;
            }
        }
        """;
}
